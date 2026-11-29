using System.Security.Cryptography;

using Choco.Domain.Primitives.Entities;

namespace Choco.Domain.MediaItems;

public sealed class Media : AggregateRoot, IAuditable
{
    public const long MaxSize = 10 * 1024 * 1024;
    public const int ContentTypeMaxLength = 32;
    public const int StorageTokenLength = 26;
    public const int StatusMaxLength = 16;

    private const string StorageTokenAlphabet = "abcdefghijklmnopqrstuvwxyz234567";

    public static readonly IReadOnlyList<string> AllowedContentTypes = ["image/jpeg", "image/png", "image/webp"];

    public Guid OwnerId { get; private set; }
    public string StorageToken { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long Size { get; private set; }
    public MediaStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ModifiedAt { get; private set; }

    private Media() { }

    private Media(Guid id, Guid ownerId, string storageToken, string contentType, long size)
        : base(id)
    {
        OwnerId = ownerId;
        StorageToken = storageToken;
        ContentType = contentType;
        Size = size;
        Status = MediaStatus.Pending;
    }

    public static Media Create(Guid ownerId, string contentType, long size)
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
            size);
    }
}
