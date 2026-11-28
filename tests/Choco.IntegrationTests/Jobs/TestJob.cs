using Choco.Application.Abstractions.Jobs;

namespace Choco.IntegrationTests.Jobs;

public sealed record TestJob(string Value) : IJob
{
    public const string Name = "test-job";
}
