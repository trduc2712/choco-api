using System.Collections.Concurrent;

namespace Choco.IntegrationTests.Jobs;

public sealed class TestJobScript
{
    private static readonly Func<TestJob, int, CancellationToken, Task> Succeed = (_, _, _) => Task.CompletedTask;

    private readonly ConcurrentQueue<string> _started = new();
    private readonly ConcurrentQueue<string> _finalFailures = new();
    private int _calls;
    private int _finalFailureCalls;

    public Func<TestJob, int, CancellationToken, Task> OnHandle { get; set; } = Succeed;

    public Func<TestJob, int, CancellationToken, Task> OnFinalFailure { get; set; } = Succeed;

    public IReadOnlyList<string> Started => [.. _started];

    public IReadOnlyList<string> FinalFailures => [.. _finalFailures];

    public void Reset()
    {
        _started.Clear();
        _finalFailures.Clear();
        _calls = 0;
        _finalFailureCalls = 0;
        OnHandle = Succeed;
        OnFinalFailure = Succeed;
    }

    internal Task RunAsync(TestJob job, CancellationToken cancellationToken)
    {
        int call = Interlocked.Increment(ref _calls);
        _started.Enqueue(job.Value);

        return OnHandle(job, call, cancellationToken);
    }

    internal Task RunFinalFailureAsync(TestJob job, CancellationToken cancellationToken)
    {
        int call = Interlocked.Increment(ref _finalFailureCalls);
        _finalFailures.Enqueue(job.Value);

        return OnFinalFailure(job, call, cancellationToken);
    }
}
