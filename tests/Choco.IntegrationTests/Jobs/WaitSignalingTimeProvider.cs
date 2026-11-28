using Microsoft.Extensions.Time.Testing;

namespace Choco.IntegrationTests.Jobs;

internal sealed class WaitSignalingTimeProvider : TimeProvider
{
    private readonly SemaphoreSlim _waits = new(0);

    public FakeTimeProvider Clock { get; } = new(ChocoApiFactory.StartTime);

    public override DateTimeOffset GetUtcNow()
    {
        return Clock.GetUtcNow();
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ITimer timer = Clock.CreateTimer(callback, state, dueTime, period);
        _waits.Release();

        return timer;
    }

    public async Task WaitForTimerAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (!await _waits.WaitAsync(timeout, cancellationToken))
        {
            throw new TimeoutException("No timer was created in time.");
        }
    }
}
