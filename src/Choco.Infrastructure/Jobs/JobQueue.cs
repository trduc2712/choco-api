using System.Text.Json;

using Choco.Application.Abstractions.Jobs;
using Choco.Infrastructure.Persistence;

namespace Choco.Infrastructure.Jobs;

internal sealed class JobQueue(ChocoDbContext dbContext, JobTypes jobTypes, TimeProvider timeProvider) : IJobQueue
{
    public void Enqueue<TJob>(TJob job)
        where TJob : IJob
    {
        JobRegistration registration = jobTypes.GetByType(typeof(TJob));
        DateTimeOffset now = timeProvider.GetUtcNow();

        dbContext.Set<Job>().Add(new Job
        {
            Id = Guid.CreateVersion7(now),
            Type = registration.Name,
            Payload = JsonSerializer.Serialize(job, JsonSerializerOptions.Web),
            RunAfter = now,
            CreatedAt = now
        });
    }
}
