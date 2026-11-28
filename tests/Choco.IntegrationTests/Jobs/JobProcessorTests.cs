using System.Text.Json;

using Choco.Application.Abstractions.Jobs;
using Choco.Domain.Primitives.Persistence;
using Choco.Infrastructure.Jobs;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Choco.IntegrationTests.Jobs;

public sealed class JobProcessorTests : IClassFixture<JobsApiFactory>, IAsyncLifetime
{
    private static readonly TimeSpan HandlerTimeout = TimeSpan.FromSeconds(10);

    private readonly JobsApiFactory _factory;

    public JobProcessorTests(JobsApiFactory factory)
    {
        _factory = factory;
    }

    public async ValueTask InitializeAsync()
    {
        await _factory.ResetAsync();
        _factory.Script.Reset();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EnqueuedJob_IsSavedWithTheChangesOfItsUnitOfWork()
    {
        await EnqueueAsync("value");

        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.Type.Should().Be(TestJob.Name);
        JsonDocument.Parse(job.Payload).RootElement.GetProperty("value").GetString().Should().Be("value");
        job.Attempts.Should().Be(0);
        job.RunAfter.Should().Be(ChocoApiFactory.StartTime);
        job.CreatedAt.Should().Be(ChocoApiFactory.StartTime);
        job.LockedUntil.Should().BeNull();
        job.FailedAt.Should().BeNull();
        job.LastError.Should().BeNull();
    }

    [Fact]
    public async Task EnqueuedJob_WhenTheTransactionIsRolledBack_IsNotSaved()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        IJobQueue queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
        IUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        Func<Task> failing = () => unitOfWork.InTransactionAsync<bool>(async () =>
        {
            queue.Enqueue(new TestJob("value"));
            await unitOfWork.SaveChangesAsync(TestContext.Current.CancellationToken);

            throw new InvalidOperationException("change-failed");
        }, TestContext.Current.CancellationToken);

        await failing.Should().ThrowAsync<InvalidOperationException>();
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task PendingJob_RunsItsHandlerAndIsDeleted()
    {
        await EnqueueAsync("value");

        bool processed = await ProcessNextAsync();

        processed.Should().BeTrue();
        _factory.Script.Started.Should().Equal("value");
        (await ReadJobsAsync()).Should().BeEmpty();
        (await ProcessNextAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task FailingJob_IsRetriedAfterTheBackoff()
    {
        await EnqueueAsync("value");
        _factory.Script.OnHandle = (_, call, _) => call == 1
            ? throw new InvalidOperationException("handler-failed")
            : Task.CompletedTask;

        bool processed = await ProcessNextAsync();

        processed.Should().BeTrue();
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.Attempts.Should().Be(1);
        job.RunAfter.Should().Be(ChocoApiFactory.StartTime + JobProcessor.FirstRetryDelay);
        job.LockedUntil.Should().BeNull();
        job.FailedAt.Should().BeNull();
        job.LastError.Should().Be("System.InvalidOperationException: handler-failed");
        (await ProcessNextAsync()).Should().BeFalse();

        _factory.TimeProvider.Advance(JobProcessor.FirstRetryDelay);

        (await ProcessNextAsync()).Should().BeTrue();
        _factory.Script.Started.Should().Equal("value", "value");
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task JobThatKeepsFailing_FailsForGoodAfterTheLastAttempt()
    {
        await EnqueueAsync("value");
        _factory.Script.OnHandle = (_, _, _) => throw new InvalidOperationException("handler-failed");

        for (int attempt = 1; attempt < JobProcessor.MaxAttempts; attempt++)
        {
            (await ProcessNextAsync()).Should().BeTrue();
            _factory.TimeProvider.Advance(JobProcessor.RetryDelay(attempt));
        }

        _factory.Script.FinalFailures.Should().BeEmpty();
        DateTimeOffset lastAttemptAt = _factory.TimeProvider.GetUtcNow();
        bool processed = await ProcessNextAsync();

        processed.Should().BeTrue();
        _factory.Script.Started.Should().HaveCount(JobProcessor.MaxAttempts);
        _factory.Script.FinalFailures.Should().Equal("value");
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.Attempts.Should().Be(JobProcessor.MaxAttempts);
        job.FailedAt.Should().Be(lastAttemptAt);
        job.LockedUntil.Should().BeNull();
        job.LastError.Should().Be("System.InvalidOperationException: handler-failed");

        _factory.TimeProvider.Advance(TimeSpan.FromDays(1));

        (await ProcessNextAsync()).Should().BeFalse();
        _factory.Script.FinalFailures.Should().Equal("value");
    }

    [Fact]
    public async Task LastAttemptThatNeverFinished_FailsForGoodWhenItsLeaseEnds()
    {
        await InsertClaimedJobAsync("value", JobProcessor.MaxAttempts);

        bool processed = await ProcessNextAsync();

        processed.Should().BeTrue();
        _factory.Script.Started.Should().BeEmpty();
        _factory.Script.FinalFailures.Should().Equal("value");
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.Attempts.Should().Be(JobProcessor.MaxAttempts + 1);
        job.FailedAt.Should().Be(ChocoApiFactory.StartTime);
        job.LockedUntil.Should().BeNull();
        job.LastError.Should().Be(JobProcessor.LastAttemptLostError);
    }

    [Fact]
    public async Task FinalFailureHandlerThatFails_RunsAgainWhenItsLeaseEnds()
    {
        await InsertClaimedJobAsync("value", JobProcessor.MaxAttempts);
        _factory.Script.OnFinalFailure = (_, call, _) => call == 1
            ? throw new InvalidOperationException("final-failure-failed")
            : Task.CompletedTask;

        Func<Task<bool>> firstRun = ProcessNextAsync;

        await firstRun.Should().ThrowAsync<InvalidOperationException>();
        Job waiting = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        waiting.FailedAt.Should().BeNull();
        waiting.LockedUntil.Should().Be(ChocoApiFactory.StartTime + JobProcessor.LeaseDuration);
        (await ProcessNextAsync()).Should().BeFalse();

        _factory.TimeProvider.Advance(JobProcessor.LeaseDuration);

        (await ProcessNextAsync()).Should().BeTrue();
        _factory.Script.Started.Should().BeEmpty();
        _factory.Script.FinalFailures.Should().Equal("value", "value");
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.FailedAt.Should().Be(ChocoApiFactory.StartTime + JobProcessor.LeaseDuration);
        job.LockedUntil.Should().BeNull();
    }

    [Fact]
    public async Task JobStoppedByShutdown_IsReleasedWithoutUsingAnAttempt()
    {
        await EnqueueAsync("value");
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.Script.OnHandle = async (_, call, cancellationToken) =>
        {
            if (call != 1)
            {
                return;
            }

            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, _factory.TimeProvider, cancellationToken);
        };
        using CancellationTokenSource shutdown = new();

        Task<bool> worker = _factory.Services.GetRequiredService<JobProcessor>().ProcessNextAsync(shutdown.Token);
        await started.Task.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        await shutdown.CancelAsync();

        Func<Task<bool>> stopping = () => worker.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        await stopping.Should().ThrowAsync<OperationCanceledException>();
        Job released = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        released.Attempts.Should().Be(0);
        released.LockedUntil.Should().BeNull();
        released.LastError.Should().BeNull();

        (await ProcessNextAsync()).Should().BeTrue();
        _factory.Script.Started.Should().Equal("value", "value");
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task JobBeingRun_IsSkippedByAnotherWorker()
    {
        await EnqueueAsync("value-1");
        await EnqueueAsync("value-2");
        TaskCompletionSource firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.Script.OnHandle = (_, call, _) =>
        {
            if (call != 1)
            {
                return Task.CompletedTask;
            }

            firstStarted.SetResult();
            return releaseFirst.Task;
        };

        Task<bool> firstWorker = ProcessNextAsync();
        await firstStarted.Task.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);

        (await ProcessNextAsync()).Should().BeTrue();
        (await ProcessNextAsync()).Should().BeFalse();

        releaseFirst.SetResult();

        (await firstWorker.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken)).Should().BeTrue();
        _factory.Script.Started.Should().BeEquivalentTo("value-1", "value-2");
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task JobWhoseLeaseExpired_IsTakenAgain()
    {
        await EnqueueAsync("value");
        TaskCompletionSource firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.Script.OnHandle = (_, call, _) =>
        {
            if (call != 1)
            {
                return Task.CompletedTask;
            }

            firstStarted.SetResult();
            return releaseFirst.Task;
        };

        Task<bool> firstWorker = ProcessNextAsync();
        await firstStarted.Task.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        Job claimed = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        claimed.LockedUntil.Should().Be(ChocoApiFactory.StartTime + JobProcessor.LeaseDuration);

        _factory.TimeProvider.Advance(JobProcessor.LeaseDuration);

        (await ProcessNextAsync()).Should().BeTrue();
        _factory.Script.Started.Should().Equal("value", "value");

        releaseFirst.SetResult();

        (await firstWorker.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken)).Should().BeTrue();
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task WorkerThatLostItsLease_LeavesTheJobToTheWorkerThatTookItAgain()
    {
        await EnqueueAsync("value");
        TaskCompletionSource firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource secondStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseSecond = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.Script.OnHandle = async (_, call, _) =>
        {
            if (call == 1)
            {
                firstStarted.SetResult();
                await releaseFirst.Task;
                throw new InvalidOperationException("handler-failed");
            }

            secondStarted.SetResult();
            await releaseSecond.Task;
        };

        Task<bool> firstWorker = ProcessNextAsync();
        await firstStarted.Task.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        _factory.TimeProvider.Advance(JobProcessor.LeaseDuration);
        Task<bool> secondWorker = ProcessNextAsync();
        await secondStarted.Task.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);

        releaseFirst.SetResult();

        (await firstWorker.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken)).Should().BeTrue();
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.Attempts.Should().Be(2);
        job.RunAfter.Should().Be(ChocoApiFactory.StartTime);
        job.LockedUntil.Should().Be(ChocoApiFactory.StartTime + (JobProcessor.LeaseDuration * 2));
        job.FailedAt.Should().BeNull();
        job.LastError.Should().BeNull();

        releaseSecond.SetResult();

        (await secondWorker.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken)).Should().BeTrue();
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task JobThatOutlivesItsLease_IsCancelledAndRetried()
    {
        await EnqueueAsync("value");
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.Script.OnHandle = async (_, _, cancellationToken) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, _factory.TimeProvider, cancellationToken);
        };

        Task<bool> worker = ProcessNextAsync();
        await started.Task.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        _factory.TimeProvider.Advance(JobProcessor.LeaseDuration);

        (await worker.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken)).Should().BeTrue();
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.Attempts.Should().Be(1);
        job.RunAfter.Should().Be(ChocoApiFactory.StartTime + JobProcessor.LeaseDuration + JobProcessor.FirstRetryDelay);
        job.LockedUntil.Should().BeNull();
        job.FailedAt.Should().BeNull();
        job.LastError.Should().Be(
            $"System.TimeoutException: The job did not finish within its lease of {JobProcessor.LeaseDuration}.");
    }

    [Fact]
    public async Task JobOfATypeThisVersionDoesNotKnow_IsLeftForAnotherVersion()
    {
        Guid jobId = new("0196a5e0-0000-7000-8000-000000000001");
        await _factory.ExecuteDbContextAsync(async dbContext =>
        {
            dbContext.Set<Job>().Add(new Job
            {
                Id = jobId,
                Type = "unknown-type",
                Payload = "{}",
                RunAfter = ChocoApiFactory.StartTime,
                CreatedAt = ChocoApiFactory.StartTime
            });

            return await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        bool processed = await ProcessNextAsync();

        processed.Should().BeFalse();
        _factory.Script.Started.Should().BeEmpty();
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.Id.Should().Be(jobId);
        job.Attempts.Should().Be(0);
        job.LockedUntil.Should().BeNull();
        job.FailedAt.Should().BeNull();
        job.LastError.Should().BeNull();
    }

    private async Task EnqueueAsync(string value)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IJobQueue>().Enqueue(new TestJob(value));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task InsertClaimedJobAsync(string value, int attempts)
    {
        return _factory.ExecuteDbContextAsync(async dbContext =>
        {
            dbContext.Set<Job>().Add(new Job
            {
                Id = Guid.CreateVersion7(ChocoApiFactory.StartTime),
                Type = TestJob.Name,
                Payload = JsonSerializer.Serialize(new TestJob(value), JsonSerializerOptions.Web),
                Attempts = attempts,
                RunAfter = ChocoApiFactory.StartTime,
                LockedUntil = ChocoApiFactory.StartTime,
                CreatedAt = ChocoApiFactory.StartTime
            });

            return await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
    }

    private Task<bool> ProcessNextAsync()
    {
        return _factory.Services.GetRequiredService<JobProcessor>()
            .ProcessNextAsync(TestContext.Current.CancellationToken);
    }

    private Task<List<Job>> ReadJobsAsync()
    {
        return _factory.ExecuteDbContextAsync(dbContext => dbContext.Set<Job>()
            .AsNoTracking()
            .OrderBy(job => job.CreatedAt)
            .ThenBy(job => job.Id)
            .ToListAsync(TestContext.Current.CancellationToken));
    }
}
