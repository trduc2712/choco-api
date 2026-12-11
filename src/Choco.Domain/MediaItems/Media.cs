using System.Security.Cryptography;

using Choco.Domain.Primitives.Entities;
using Choco.SharedKernel.Results;

namespace Choco.Domain.MediaItems;

public sealed class Media : AggregateRoot, IAuditable
{
    public const long MaxSize = 10 * 1024 * 1024;
    public const int ContentTypeMaxLength = 32;
    public const int StorageTokenLength = 26;
    public const int StatusMaxLength = 16;
    public const long MaxPixels = 40_000_000;
    public const int MaxSide = 8192;

    private const string StorageTokenAlphabet = "abcdefghijklmnopqrstuvwxyz234567";

    public static readonly IReadOnlyList<string> AllowedContentTypes = ["image/jpeg", "image/png", "image/webp"];
    public static readonly IReadOnlyList<int> VariantWidths = [320, 640, 1080];
    public static readonly TimeSpan UploadWindow = TimeSpan.FromHours(1);

    public Guid OwnerId { get; private set; }
    public string StorageToken { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long Size { get; private set; }
    public MediaStatus Status { get; private set; }
    public DateTimeOffset UploadExpiresAt { get; private set; }
    public long? VariantBytes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ModifiedAt { get; private set; }

    public bool IsUploadCompleted => Status is MediaStatus.Processing or MediaStatus.Ready;

    private Media() { }

    private Media(
        Guid id, Guid ownerId, string storageToken, string contentType, long size, DateTimeOffset uploadExpiresAt)
        : base(id)
    {
        OwnerId = ownerId;
        StorageToken = storageToken;
        ContentType = contentType;
        Size = size;
        Status = MediaStatus.Pending;
        UploadExpiresAt = uploadExpiresAt;
    }

    public static Media Create(Guid ownerId, string contentType, long size, DateTimeOffset now)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Value cannot be empty.", nameof(ownerId));
        }

        if (!AllowedContentTypes.Contains(contentType))
        {
            throw new ArgumentException("Content type is not allowed.", nameof(contentType));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, MaxSize);

        return new Media(
            Guid.CreateVersion7(),
            ownerId,
            RandomNumberGenerator.GetString(StorageTokenAlphabet, StorageTokenLength),
            contentType,
            size,
            now + UploadWindow);
    }

    public Result CheckUploadCanComplete(DateTimeOffset now)
    {
        if (Status == MediaStatus.Failed)
        {
            return Result.Failure(MediaErrors.Failed);
        }

        if (Status == MediaStatus.Pending && now >= UploadExpiresAt)
        {
            return Result.Failure(MediaErrors.UploadExpired);
        }

        return Result.Success();
    }

    public Result StartProcessing(long uploadedSize, string uploadedContentType)
    {
        if (Status != MediaStatus.Pending)
        {
            throw new InvalidOperationException($"Only pending media can start processing, not {Status} media.");
        }

        if (uploadedSize != Size || uploadedContentType != ContentType)
        {
            Status = MediaStatus.Failed;

            return Result.Failure(MediaErrors.UploadRejected);
        }

        Status = MediaStatus.Processing;

        return Result.Success();
    }

    public void MarkReady(long variantBytes)
    {
        EnsureProcessing();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(variantBytes);

        Status = MediaStatus.Ready;
        VariantBytes = variantBytes;
    }

    public void MarkFailed()
    {
        EnsureProcessing();

        Status = MediaStatus.Failed;
    }

    private void EnsureProcessing()
    {
        if (Status != MediaStatus.Processing)
        {
            throw new InvalidOperationException($"Only processing media can finish processing, not {Status} media.");
        }
    }
}
