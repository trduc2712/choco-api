using Choco.Application.Abstractions.Jobs;

namespace Choco.Infrastructure.Jobs;

internal sealed class JobTypes
{
    private readonly Dictionary<string, JobRegistration> _byName;
    private readonly Dictionary<Type, JobRegistration> _byType;

    public JobTypes(IEnumerable<JobRegistration> registrations)
    {
        _byName = new Dictionary<string, JobRegistration>(StringComparer.Ordinal);
        _byType = [];

        foreach (JobRegistration registration in registrations)
        {
            if (registration.Name.Length > Job.TypeMaxLength)
            {
                throw new InvalidOperationException(
                    $"Job name '{registration.Name}' is longer than {Job.TypeMaxLength} characters.");
            }

            if (!_byName.TryAdd(registration.Name, registration))
            {
                throw new InvalidOperationException($"Job name '{registration.Name}' is registered twice.");
            }

            if (!_byType.TryAdd(registration.JobType, registration))
            {
                throw new InvalidOperationException($"Job type '{registration.JobType}' is registered twice.");
            }
        }

        Names = [.. _byName.Keys];
    }

    public string[] Names { get; }

    public JobRegistration GetByName(string name)
    {
        return _byName.TryGetValue(name, out JobRegistration? registration)
            ? registration
            : throw new InvalidOperationException($"Job name '{name}' is not registered.");
    }

    public JobRegistration GetByType(Type jobType)
    {
        return _byType.TryGetValue(jobType, out JobRegistration? registration)
            ? registration
            : throw new InvalidOperationException($"Job type '{jobType}' is not registered.");
    }
}
