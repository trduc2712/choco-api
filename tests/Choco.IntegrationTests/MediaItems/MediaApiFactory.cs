using Choco.Application.Abstractions.Images;
using Choco.Infrastructure.Images;
using Choco.IntegrationTests.Storage;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Choco.IntegrationTests.MediaItems;

public sealed class MediaApiFactory : ChocoApiFactory
{
    private readonly StorageFixture _storage;

    public MediaApiFactory(PostgresFixture postgres, StorageFixture storage) : base(postgres)
    {
        _storage = storage;
    }

    public ImageProcessorHook ImageProcessor { get; } = new(new NetVipsImageProcessor());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Storage:ServiceUrl"] = _storage.Options.ServiceUrl,
                ["Storage:Region"] = _storage.Options.Region,
                ["Storage:UploadsBucketName"] = _storage.Options.UploadsBucketName,
                ["Storage:MediaBucketName"] = _storage.Options.MediaBucketName,
                ["Storage:AccessKeyId"] = _storage.Options.AccessKeyId,
                ["Storage:SecretAccessKey"] = _storage.Options.SecretAccessKey
            }));

        builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton<IImageProcessor>(ImageProcessor)));
    }
}
