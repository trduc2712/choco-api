using Choco.Application.Abstractions.Jobs;

namespace Choco.IntegrationTests.Jobs;

internal sealed class TestJobHandler(TestJobScript script) : IJobHandler<TestJob>
{
    public Task HandleAsync(TestJob job, CancellationToken cancellationToken)
    {
        return script.RunAsync(job, cancellationToken);
    }

    public Task HandleFinalFailureAsync(TestJob job, CancellationToken cancellationToken)
    {
        return script.RunFinalFailureAsync(job, cancellationToken);
    }
}
