namespace Choco.Infrastructure.Jobs;

internal sealed class Job
{
    public const int TypeMaxLength = 200;
    public const int LastErrorMaxLength = 2000;

    public Guid Id { get; init; }

    public string Type { get; init; } = null!;

    public string Payload { get; init; } = null!;

    public int Attempts { get; init; }

    public DateTimeOffset RunAfter { get; init; }

    public DateTimeOffset? LockedUntil { get; init; }

    public DateTimeOffset? FailedAt { get; init; }

    public string? LastError { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}
