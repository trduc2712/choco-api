using Microsoft.Extensions.DependencyInjection;

namespace Choco.Application.Abstractions.Jobs;

public static class JobRegistrationExtensions
{
    public static IServiceCollection AddJob<TJob, THandler>(this IServiceCollection services, string name)
        where TJob : IJob
        where THandler : class, IJobHandler<TJob>
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        services.AddScoped<IJobHandler<TJob>, THandler>();
        services.AddSingleton(new JobRegistration(
            name,
            typeof(TJob),
            (serviceProvider, job, cancellationToken) => serviceProvider
                .GetRequiredService<IJobHandler<TJob>>()
                .HandleAsync((TJob)job, cancellationToken),
            (serviceProvider, job, cancellationToken) => serviceProvider
                .GetRequiredService<IJobHandler<TJob>>()
                .HandleFinalFailureAsync((TJob)job, cancellationToken)));

        return services;
    }
}
