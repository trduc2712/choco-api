namespace Choco.Application.Abstractions.Jobs;

public interface IJobQueue
{
    void Enqueue<TJob>(TJob job)
        where TJob : IJob;
}
