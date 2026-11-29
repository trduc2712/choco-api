using Choco.IntegrationTests.Storage;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Choco.IntegrationTests.MediaItems;

public sealed class MediaApiFactory : ChocoApiFactory
{
    private readonly StorageFixture _storage;

    public MediaApiFactory(PostgresFixture postgres, StorageFixture storage) : base(postgres)
    {
        _storage = storage;
    }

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
    }
}
