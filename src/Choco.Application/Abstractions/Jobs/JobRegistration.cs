namespace Choco.Application.Abstractions.Jobs;

public sealed record JobRegistration(
    string Name,
    Type JobType,
    Func<IServiceProvider, IJob, CancellationToken, Task> Handle,
    Func<IServiceProvider, IJob, CancellationToken, Task> HandleFinalFailure);
