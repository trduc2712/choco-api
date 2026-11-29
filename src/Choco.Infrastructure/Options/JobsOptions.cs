using System.ComponentModel.DataAnnotations;

namespace Choco.Infrastructure.Options;

internal sealed class JobsOptions
{
    public const string SectionName = "Jobs";

    public bool WorkerEnabled { get; set; } = true;

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00",
        ErrorMessage = $"'{SectionName}:{nameof(PollInterval)}' must be between 1 second and 1 hour.")]
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);
}
