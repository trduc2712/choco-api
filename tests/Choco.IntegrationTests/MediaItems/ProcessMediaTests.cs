using Choco.Application.Abstractions.Jobs;
using Choco.Application.Abstractions.Storage;
using Choco.Application.MediaItems;
using Choco.Application.MediaItems.ProcessMedia;
using Choco.Domain.MediaItems;
using Choco.Domain.Primitives.Persistence;
using Choco.Domain.Users;
using Choco.Infrastructure.Jobs;
using Choco.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NetVips;

namespace Choco.IntegrationTests.MediaItems;

public sealed class ProcessMediaTests : IClassFixture<MediaApiFactory>, IAsyncLifetime
{
    private const string JpegContentType = "image/jpeg";

    private readonly MediaApiFactory _factory;
    private readonly IObjectStorage _storage;
    private readonly JobProcessor _jobProcessor;

    public ProcessMediaTests(MediaApiFactory factory)
    {
        _factory = factory;
        _storage = factory.Services.GetRequiredService<IObjectStorage>();
        _jobProcessor = factory.Services.GetRequiredService<JobProcessor>();
    }

    public async ValueTask InitializeAsync()
    {
        await _factory.ResetAsync();
        _factory.ImageProcessor.AfterCreateVariants = null;
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ValidImage_WritesEachVariantMarksMediaReadyAndDeletesTheOriginal()
    {
        Media media = await AddProcessingMediaAsync(CreateJpeg());

        await RunJobAsync();

        Media processed = await ReadMediaAsync(media.Id);
        processed.Status.Should().Be(MediaStatus.Ready);
        List<StoredObject?> variants = await ReadVariantsAsync(media);
        variants.Should().AllSatisfy(variant => variant!.ContentType.Should().Be("image/webp"));
        processed.VariantBytes.Should().Be(variants.Sum(variant => variant!.Size));
        (await _storage.GetInfoAsync(StorageBucket.Uploads, media.StorageToken, TestContext.Current.CancellationToken))
            .Should().BeNull();
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task ImageOfMaxSize_IsProcessed()
    {
        Media media = await AddProcessingMediaAsync(PadTo(CreateJpeg(), Media.MaxSize));

        await RunJobAsync();

        (await ReadMediaAsync(media.Id)).Status.Should().Be(MediaStatus.Ready);
    }

    [Fact]
    public async Task FileOverMaxSize_MarksMediaFailed()
    {
        Media media = await AddProcessingMediaAsync(PadTo(CreateJpeg(), Media.MaxSize + 1), declaredSize: Media.MaxSize);

        await RunJobAsync();

        await ShouldBeFailedWithoutVariantsAsync(media);
    }

    [Fact]
    public async Task MissingOriginal_MarksMediaFailed()
    {
        Media media = await AddProcessingMediaAsync(null, declaredSize: 1024);

        await RunJobAsync();

        await ShouldBeFailedWithoutVariantsAsync(media);
    }

    [Fact]
    public async Task RefusedImage_MarksMediaFailedAndKeepsTheOriginal()
    {
        Media media = await AddProcessingMediaAsync(CreateImage(".gif"));

        await RunJobAsync();

        await ShouldBeFailedWithoutVariantsAsync(media);
        (await _storage.GetInfoAsync(StorageBucket.Uploads, media.StorageToken, TestContext.Current.CancellationToken))
            .Should().NotBeNull();
    }

    [Fact]
    public async Task MediaThatIsNoLongerProcessing_IsLeftAlone()
    {
        Media media = await AddProcessingMediaAsync(CreateJpeg());
        await MarkReadyElsewhere(media.Id, 1);

        await RunJobAsync();

        Media unchanged = await ReadMediaAsync(media.Id);
        unchanged.Status.Should().Be(MediaStatus.Ready);
        unchanged.VariantBytes.Should().Be(1);
        (await ReadVariantsAsync(media)).Should().AllSatisfy(variant => variant.Should().BeNull());
        (await _storage.GetInfoAsync(StorageBucket.Uploads, media.StorageToken, TestContext.Current.CancellationToken))
            .Should().NotBeNull();
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task RetryAfterAnAttemptWroteSomeVariants_ReplacesThemAndMarksMediaReady()
    {
        Media media = await AddProcessingMediaAsync(CreateJpeg());
        string firstVariant = MediaStorageKeys.Variant(media.StorageToken, Media.VariantWidths[0]);
        using MemoryStream partial = new("content"u8.ToArray());
        await _storage.PutAsync(
            StorageBucket.Media, firstVariant, partial, "image/webp", TestContext.Current.CancellationToken);

        await RunJobAsync();

        Media processed = await ReadMediaAsync(media.Id);
        processed.Status.Should().Be(MediaStatus.Ready);
        List<StoredObject?> variants = await ReadVariantsAsync(media);
        variants[0]!.Size.Should().NotBe("content".Length);
        processed.VariantBytes.Should().Be(variants.Sum(variant => variant!.Size));
    }

    [Fact]
    public async Task WorkerThatLostItsLease_LeavesMediaReadyByAnotherWorkerAndKeepsTheOriginal()
    {
        Media media = await AddProcessingMediaAsync(CreateJpeg());
        _factory.ImageProcessor.AfterCreateVariants = () =>
            MarkReadyElsewhere(media.Id, 1).GetAwaiter().GetResult();

        await RunJobAsync();

        Media other = await ReadMediaAsync(media.Id);
        other.Status.Should().Be(MediaStatus.Ready);
        other.VariantBytes.Should().Be(1);
        (await _storage.GetInfoAsync(StorageBucket.Uploads, media.StorageToken, TestContext.Current.CancellationToken))
            .Should().NotBeNull();
        Job job = (await ReadJobsAsync()).Should().ContainSingle().Subject;
        job.LastError.Should().StartWith(typeof(DbUpdateConcurrencyException).FullName);
    }

    [Fact]
    public async Task JobThatFailsEveryAttempt_MarksMediaFailed()
    {
        Media media = await AddProcessingMediaAsync(CreateJpeg());
        _factory.ImageProcessor.AfterCreateVariants = () => throw new InvalidOperationException("Processing failed.");

        for (int attempt = 1; attempt <= JobProcessor.MaxAttempts; attempt++)
        {
            await RunJobAsync();
            _factory.TimeProvider.Advance(JobProcessor.RetryDelay(attempt));
        }

        (await ReadMediaAsync(media.Id)).Status.Should().Be(MediaStatus.Failed);
        (await ReadJobsAsync()).Should().ContainSingle().Which.FailedAt.Should().NotBeNull();
    }

    private async Task ShouldBeFailedWithoutVariantsAsync(Media media)
    {
        (await ReadMediaAsync(media.Id)).Status.Should().Be(MediaStatus.Failed);
        (await ReadVariantsAsync(media)).Should().AllSatisfy(variant => variant.Should().BeNull());
        (await ReadJobsAsync()).Should().BeEmpty();
    }

    private async Task<Media> AddProcessingMediaAsync(byte[]? original, long? declaredSize = null)
    {
        long size = declaredSize ?? original!.Length;
        User user = User.Create("identity-id", "username", "Display Name", null);
        Media media = Media.Create(user.Id, JpegContentType, size, ChocoApiFactory.StartTime);
        media.StartProcessing(size, JpegContentType);

        using IServiceScope scope = _factory.Services.CreateScope();
        ChocoDbContext dbContext = scope.ServiceProvider.GetRequiredService<ChocoDbContext>();
        dbContext.Add(user);
        dbContext.Add(media);
        scope.ServiceProvider.GetRequiredService<IJobQueue>().Enqueue(new ProcessMediaJob(media.Id));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);

        if (original is not null)
        {
            using MemoryStream content = new(original);
            await _storage.PutAsync(
                StorageBucket.Uploads, media.StorageToken, content, JpegContentType, TestContext.Current.CancellationToken);
        }

        return media;
    }

    private Task MarkReadyElsewhere(Guid mediaId, long variantBytes)
    {
        return _factory.ExecuteDbContextAsync(async dbContext =>
        {
            Media media = await dbContext.Set<Media>().SingleAsync(row => row.Id == mediaId, TestContext.Current.CancellationToken);
            media.MarkReady(variantBytes);
            return await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
    }

    private async Task RunJobAsync()
    {
        (await _jobProcessor.ProcessNextAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    private Task<Media> ReadMediaAsync(Guid id)
    {
        return _factory.ExecuteDbContextAsync(dbContext => dbContext.Set<Media>()
            .AsNoTracking()
            .SingleAsync(media => media.Id == id, TestContext.Current.CancellationToken));
    }

    private Task<List<Job>> ReadJobsAsync()
    {
        return _factory.ExecuteDbContextAsync(dbContext => dbContext.Set<Job>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken));
    }

    private async Task<List<StoredObject?>> ReadVariantsAsync(Media media)
    {
        List<StoredObject?> variants = [];

        foreach (int width in Media.VariantWidths)
        {
            variants.Add(await _storage.GetInfoAsync(
                StorageBucket.Media, MediaStorageKeys.Variant(media.StorageToken, width), TestContext.Current.CancellationToken));
        }

        return variants;
    }

    private static byte[] PadTo(byte[] image, long length)
    {
        byte[] padded = new byte[length];
        image.CopyTo(padded, 0);

        return padded;
    }

    private static byte[] CreateJpeg()
    {
        return CreateImage(".jpg");
    }

    private static byte[] CreateImage(string format)
    {
        using Image coordinates = Image.Xyz(1200, 900);
        using Image band = coordinates[0].Cast(Enums.BandFormat.Uchar);
        using Image image = band.Bandjoin(band, band);

        return image.WriteToBuffer(format);
    }
}
