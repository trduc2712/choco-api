using Choco.Application.Abstractions.Images;
using Choco.Application.Abstractions.Jobs;
using Choco.Application.Abstractions.Storage;
using Choco.Domain.MediaItems;
using Choco.Domain.Primitives.Persistence;
using Choco.SharedKernel.Results;

namespace Choco.Application.MediaItems.ProcessMedia;

internal sealed class ProcessMediaJobHandler(
    IMediaRepository mediaRepository,
    IUnitOfWork unitOfWork,
    IObjectStorage objectStorage,
    IImageProcessor imageProcessor) : IJobHandler<ProcessMediaJob>
{
    private const string VariantContentType = "image/webp";

    public async Task HandleAsync(ProcessMediaJob job, CancellationToken cancellationToken)
    {
        Media? media = await mediaRepository.GetByIdAsync(job.MediaId, cancellationToken);

        if (media is not { Status: MediaStatus.Processing })
        {
            return;
        }

        byte[]? original = await ReadOriginalAsync(media.StorageToken, cancellationToken);

        if (original is null)
        {
            await MarkFailedAsync(media, cancellationToken);
            return;
        }

        Result<IReadOnlyList<ImageVariant>> variants =
            imageProcessor.CreateVariants(original, Media.VariantWidths, cancellationToken);

        if (variants.IsFailure)
        {
            await MarkFailedAsync(media, cancellationToken);
            return;
        }

        foreach (ImageVariant variant in variants.Value)
        {
            using MemoryStream content = new(variant.Content, writable: false);

            await objectStorage.PutAsync(
                StorageBucket.Media,
                MediaStorageKeys.Variant(media.StorageToken, variant.Width),
                content,
                VariantContentType,
                cancellationToken);
        }

        media.MarkReady(variants.Value.Sum(variant => (long)variant.Content.Length));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await objectStorage.DeleteAsync(StorageBucket.Uploads, media.StorageToken, cancellationToken);
    }

    public async Task HandleFinalFailureAsync(ProcessMediaJob job, CancellationToken cancellationToken)
    {
        Media? media = await mediaRepository.GetByIdAsync(job.MediaId, cancellationToken);

        if (media is not { Status: MediaStatus.Processing })
        {
            return;
        }

        await MarkFailedAsync(media, cancellationToken);
    }

    private async Task<byte[]?> ReadOriginalAsync(string storageToken, CancellationToken cancellationToken)
    {
        await using Stream? stream = await objectStorage.GetAsync(StorageBucket.Uploads, storageToken, cancellationToken);

        if (stream is null)
        {
            return null;
        }

        byte[] buffer = new byte[Media.MaxSize + 1];
        int length = 0;
        int read;

        while (length < buffer.Length
            && (read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken)) > 0)
        {
            length += read;
        }

        return length > Media.MaxSize ? null : buffer[..length];
    }

    private async Task MarkFailedAsync(Media media, CancellationToken cancellationToken)
    {
        media.MarkFailed();
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
