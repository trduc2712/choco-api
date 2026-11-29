using System.Text.Json;

using Choco.Application.Abstractions.Jobs;
using Choco.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Choco.Infrastructure.Jobs;

internal sealed partial class JobProcessor(
    IServiceScopeFactory scopeFactory,
    JobTypes jobTypes,
    TimeProvider timeProvider,
    ILogger<JobProcessor> logger)
{
    public const int MaxAttempts = 3;

    public static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(30);

    public static readonly string LastAttemptLostError =
        $"The last allowed attempt did not finish within its lease of {LeaseDuration}.";

    private readonly ILogger<JobProcessor> _logger = logger;

    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        Job? job = await ClaimAsync(cancellationToken);

        if (job is null)
        {
            return false;
        }

        JobRegistration registration = jobTypes.GetByName(job.Type);

        if (job.Attempts > MaxAttempts)
        {
            LogJobFailedForGood(null, job.Id, job.Type, MaxAttempts);
            await FailForGoodAsync(job, registration, LastAttemptLostError, cancellationToken);
            return true;
        }

        using CancellationTokenSource leaseTimeout = new(LeaseDuration, timeProvider);

        try
        {
            await InvokeAsync(registration.Handle, job, registration, leaseTimeout.Token, cancellationToken);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            await ReleaseAsync(job);
            throw;
        }
        catch (OperationCanceledException exception) when (leaseTimeout.IsCancellationRequested)
        {
            await RecordFailureAsync(
                job,
                registration,
                new TimeoutException($"The job did not finish within its lease of {LeaseDuration}.", exception),
                cancellationToken);
            return true;
        }
        catch (Exception exception)
        {
            await RecordFailureAsync(job, registration, exception, cancellationToken);
            return true;
        }

        await DeleteAsync(job, cancellationToken);
        LogJobSucceeded(job.Id, job.Type, job.Attempts);

        return true;
    }

    internal static TimeSpan RetryDelay(int attempts)
    {
        return FirstRetryDelay * Math.Pow(2, attempts - 1);
    }

    private async Task<Job?> ClaimAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset lockedUntil = now + LeaseDuration;
        string[] types = jobTypes.Names;

        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ChocoDbContext dbContext = scope.ServiceProvider.GetRequiredService<ChocoDbContext>();

        List<Job> claimed = await dbContext.Set<Job>()
            .FromSql($"""
                UPDATE jobs
                SET attempts = attempts + 1, locked_until = {lockedUntil}
                WHERE id = (
                    SELECT id
                    FROM jobs
                    WHERE failed_at IS NULL
                      AND type = ANY({types})
                      AND run_after <= {now}
                      AND (locked_until IS NULL OR locked_until <= {now})
                    ORDER BY run_after, id
                    LIMIT 1
                    FOR UPDATE SKIP LOCKED)
                RETURNING *
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return claimed.SingleOrDefault();
    }

    private async Task InvokeAsync(
        Func<IServiceProvider, IJob, CancellationToken, Task> handle,
        Job job,
        JobRegistration registration,
        CancellationToken leaseToken,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource handlerCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, leaseToken);
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        IJob payload = (IJob)JsonSerializer.Deserialize(job.Payload, registration.JobType, JsonSerializerOptions.Web)!;

        await handle(scope.ServiceProvider, payload, handlerCancellation.Token);
    }

    private async Task RecordFailureAsync(
        Job job,
        JobRegistration registration,
        Exception exception,
        CancellationToken cancellationToken)
    {
        string error = Truncate($"{exception.GetType().FullName}: {exception.Message}");

        if (job.Attempts >= MaxAttempts)
        {
            LogJobFailedForGood(exception, job.Id, job.Type, job.Attempts);
            await FailForGoodAsync(job, registration, error, cancellationToken);
            return;
        }

        DateTimeOffset runAfter = timeProvider.GetUtcNow() + RetryDelay(job.Attempts);
        LogJobFailed(exception, job.Id, job.Type, job.Attempts, runAfter);

        await UpdateAsync(job, setters => setters
            .SetProperty(row => row.RunAfter, runAfter)
            .SetProperty(row => row.LockedUntil, (DateTimeOffset?)null)
            .SetProperty(row => row.LastError, error), cancellationToken);
    }

    private async Task FailForGoodAsync(
        Job job,
        JobRegistration registration,
        string error,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource leaseTimeout = new(LeaseDuration, timeProvider);

        await InvokeAsync(registration.HandleFinalFailure, job, registration, leaseTimeout.Token, cancellationToken);

        DateTimeOffset failedAt = timeProvider.GetUtcNow();

        await UpdateAsync(job, setters => setters
            .SetProperty(row => row.FailedAt, failedAt)
            .SetProperty(row => row.LockedUntil, (DateTimeOffset?)null)
            .SetProperty(row => row.LastError, error), cancellationToken);
    }

    private async Task ReleaseAsync(Job job)
    {
        await UpdateAsync(job, setters => setters
            .SetProperty(row => row.Attempts, row => row.Attempts - 1)
            .SetProperty(row => row.LockedUntil, (DateTimeOffset?)null), CancellationToken.None);
    }

    private async Task UpdateAsync(
        Job claimed,
        Action<UpdateSettersBuilder<Job>> setters,
        CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ChocoDbContext dbContext = scope.ServiceProvider.GetRequiredService<ChocoDbContext>();

        await dbContext.Set<Job>()
            .Where(row => row.Id == claimed.Id && row.Attempts == claimed.Attempts)
            .ExecuteUpdateAsync(setters, cancellationToken);
    }

    private async Task DeleteAsync(Job claimed, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ChocoDbContext dbContext = scope.ServiceProvider.GetRequiredService<ChocoDbContext>();

        await dbContext.Set<Job>()
            .Where(row => row.Id == claimed.Id && row.Attempts == claimed.Attempts)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static string Truncate(string value)
    {
        return value.Length <= Job.LastErrorMaxLength ? value : value[..Job.LastErrorMaxLength];
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} of type {JobType} succeeded on attempt {Attempt}")]
    private partial void LogJobSucceeded(Guid jobId, string jobType, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobId} of type {JobType} failed on attempt {Attempt}; it runs again after {RunAfter}")]
    private partial void LogJobFailed(Exception exception, Guid jobId, string jobType, int attempt, DateTimeOffset runAfter);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} of type {JobType} failed on attempt {Attempt}, the last allowed; it does not run again")]
    private partial void LogJobFailedForGood(Exception? exception, Guid jobId, string jobType, int attempt);
}
