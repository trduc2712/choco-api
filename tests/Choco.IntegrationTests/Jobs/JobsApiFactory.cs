using Choco.Application.Abstractions.Jobs;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Choco.IntegrationTests.Jobs;

public sealed class JobsApiFactory : ChocoApiFactory
{
    public JobsApiFactory(PostgresFixture postgres) : base(postgres) { }

    public TestJobScript Script { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(Script);
            services.AddJob<TestJob, TestJobHandler>(TestJob.Name);
        });
    }
}
