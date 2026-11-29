using Choco.Application.Abstractions.Jobs;
using Choco.Domain.Primitives.Persistence;
using Choco.Infrastructure.Jobs;
using Choco.Infrastructure.Options;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Choco.IntegrationTests.Jobs;

public sealed class JobWorkerTests : IClassFixture<JobsApiFactory>, IAsyncLifetime
{
    private static readonly TimeSpan HandlerTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly JobsApiFactory _factory;

    public JobWorkerTests(JobsApiFactory factory)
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
    public async Task IdleWorker_RunsJobEnqueuedAfterThePollInterval()
    {
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _factory.Script.OnHandle = (_, _, _) =>
        {
            started.SetResult();
            return Task.CompletedTask;
        };
        WaitSignalingTimeProvider workerTime = new();
        using JobWorker worker = CreateWorker(workerEnabled: true, workerTime);
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await workerTime.WaitForTimerAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        await EnqueueAsync("value");

        workerTime.Clock.Advance(PollInterval);

        await started.Task.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        await workerTime.WaitForTimerAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        _factory.Script.Started.Should().Equal("value");
        (await _factory.ExecuteDbContextAsync(dbContext => dbContext.Set<Job>()
            .CountAsync(TestContext.Current.CancellationToken))).Should().Be(0);
        await worker.StopAsync(TestContext.Current.CancellationToken);
        worker.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task DisabledWorker_StopsWithoutRunningJobs()
    {
        await EnqueueAsync("value");
        using JobWorker worker = CreateWorker(workerEnabled: false, new WaitSignalingTimeProvider());

        await worker.StartAsync(TestContext.Current.CancellationToken);

        await worker.ExecuteTask!.WaitAsync(HandlerTimeout, TestContext.Current.CancellationToken);
        _factory.Script.Started.Should().BeEmpty();
    }

    private JobWorker CreateWorker(bool workerEnabled, TimeProvider workerTime)
    {
        JobsOptions options = new() { WorkerEnabled = workerEnabled, PollInterval = PollInterval };

        return new JobWorker(
            _factory.Services.GetRequiredService<JobProcessor>(),
            Microsoft.Extensions.Options.Options.Create(options),
            workerTime,
            _factory.Services.GetRequiredService<ILogger<JobWorker>>());
    }

    private async Task EnqueueAsync(string value)
    {
        using IServiceScope scope = _factory.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IJobQueue>().Enqueue(new TestJob(value));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
