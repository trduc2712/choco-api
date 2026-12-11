using Choco.Application.Abstractions.Jobs;

namespace Choco.Application.MediaItems.ProcessMedia;

public sealed record ProcessMediaJob(Guid MediaId) : IJob
{
    public const string Name = "process-media";
}
