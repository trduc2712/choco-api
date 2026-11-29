namespace Choco.Application.Abstractions.Jobs;

public interface IJobHandler<in TJob>
    where TJob : IJob
{
    Task HandleAsync(TJob job, CancellationToken cancellationToken);

    Task HandleFinalFailureAsync(TJob job, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
