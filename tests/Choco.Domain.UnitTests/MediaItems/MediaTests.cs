using Choco.Domain.MediaItems;
using Choco.SharedKernel.Results;

namespace Choco.Domain.UnitTests.MediaItems;

public sealed class MediaTests
{
    private static readonly Guid OwnerId = new("8d2e4f71-3b9a-4c05-a6d8-1e7f9c2b4a63");
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithValidData_ReturnsPendingMediaWithThatData()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);

        media.Id.Version.Should().Be(7);
        media.OwnerId.Should().Be(OwnerId);
        media.ContentType.Should().Be("image/png");
        media.Size.Should().Be(1234);
        media.Status.Should().Be(MediaStatus.Pending);
        media.UploadExpiresAt.Should().Be(Now + Media.UploadWindow);
        media.VariantBytes.Should().BeNull();
        media.IsUploadCompleted.Should().BeFalse();
        media.StorageToken.Should().MatchRegex($"^[a-z2-7]{{{Media.StorageTokenLength}}}$");
    }

    [Fact]
    public void Create_Twice_ReturnsDifferentStorageTokens()
    {
        Media first = Media.Create(OwnerId, "image/png", 1234, Now);

        Media second = Media.Create(OwnerId, "image/png", 1234, Now);

        second.StorageToken.Should().NotBe(first.StorageToken);
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("image/webp")]
    public void Create_WithAllowedContentType_ReturnsMediaWithThatContentType(string contentType)
    {
        Media media = Media.Create(OwnerId, contentType, 1234, Now);

        media.ContentType.Should().Be(contentType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("image/gif")]
    public void Create_WithContentTypeNotAllowed_ThrowsArgumentException(string? contentType)
    {
        Func<Media> act = () => Media.Create(OwnerId, contentType!, 1234, Now);

        act.Should().Throw<ArgumentException>().WithParameterName("contentType");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(Media.MaxSize)]
    public void Create_WithSizeAtLimit_ReturnsMediaWithThatSize(long size)
    {
        Media media = Media.Create(OwnerId, "image/png", size, Now);

        media.Size.Should().Be(size);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(Media.MaxSize + 1)]
    public void Create_WithSizeOutsideLimits_ThrowsArgumentOutOfRangeException(long size)
    {
        Func<Media> act = () => Media.Create(OwnerId, "image/png", size, Now);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("size");
    }

    [Fact]
    public void Create_WithEmptyOwnerId_ThrowsArgumentException()
    {
        Func<Media> act = () => Media.Create(Guid.Empty, "image/png", 1234, Now);

        act.Should().Throw<ArgumentException>().WithParameterName("ownerId");
    }

    [Fact]
    public void CheckUploadCanComplete_BeforeTheUploadExpires_Succeeds()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);

        Result result = media.CheckUploadCanComplete(media.UploadExpiresAt.AddSeconds(-1));

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CheckUploadCanComplete_OnceTheUploadExpired_ReturnsUploadExpired(int secondsAfterExpiry)
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);

        Result result = media.CheckUploadCanComplete(media.UploadExpiresAt.AddSeconds(secondsAfterExpiry));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MediaErrors.UploadExpired);
        media.Status.Should().Be(MediaStatus.Pending);
    }

    [Fact]
    public void CheckUploadCanComplete_ForFailedMedia_ReturnsFailed()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);
        media.StartProcessing(1235, "image/png");

        Result result = media.CheckUploadCanComplete(Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MediaErrors.Failed);
    }

    [Fact]
    public void CheckUploadCanComplete_ForProcessingMediaAfterTheUploadExpired_Succeeds()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);
        media.StartProcessing(1234, "image/png");

        Result result = media.CheckUploadCanComplete(media.UploadExpiresAt.AddDays(1));

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void StartProcessing_WithTheDeclaredSizeAndContentType_MovesToProcessing()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);

        Result result = media.StartProcessing(1234, "image/png");

        result.IsSuccess.Should().BeTrue();
        media.Status.Should().Be(MediaStatus.Processing);
        media.IsUploadCompleted.Should().BeTrue();
    }

    [Theory]
    [InlineData(1233, "image/png")]
    [InlineData(1235, "image/png")]
    [InlineData(1234, "image/webp")]
    public void StartProcessing_WithAnotherSizeOrContentType_ReturnsUploadRejectedAndFails(
        long uploadedSize, string uploadedContentType)
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);

        Result result = media.StartProcessing(uploadedSize, uploadedContentType);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MediaErrors.UploadRejected);
        media.Status.Should().Be(MediaStatus.Failed);
        media.IsUploadCompleted.Should().BeFalse();
    }

    [Fact]
    public void StartProcessing_ForMediaThatIsNotPending_ThrowsInvalidOperationException()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);
        media.StartProcessing(1234, "image/png");

        Func<Result> act = () => media.StartProcessing(1234, "image/png");

        act.Should().Throw<InvalidOperationException>();
        media.Status.Should().Be(MediaStatus.Processing);
    }

    [Fact]
    public void MarkReady_ForProcessingMedia_MovesToReadyWithTheVariantBytes()
    {
        Media media = CreateProcessingMedia();

        media.MarkReady(4321);

        media.Status.Should().Be(MediaStatus.Ready);
        media.VariantBytes.Should().Be(4321);
        media.IsUploadCompleted.Should().BeTrue();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void MarkReady_WithoutVariantBytes_ThrowsArgumentOutOfRangeException(long variantBytes)
    {
        Media media = CreateProcessingMedia();

        Action act = () => media.MarkReady(variantBytes);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("variantBytes");
        media.Status.Should().Be(MediaStatus.Processing);
        media.VariantBytes.Should().BeNull();
    }

    [Fact]
    public void MarkFailed_ForProcessingMedia_MovesToFailed()
    {
        Media media = CreateProcessingMedia();

        media.MarkFailed();

        media.Status.Should().Be(MediaStatus.Failed);
        media.VariantBytes.Should().BeNull();
    }

    [Fact]
    public void MarkReady_ForPendingMedia_ThrowsInvalidOperationException()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);

        Action act = () => media.MarkReady(4321);

        act.Should().Throw<InvalidOperationException>();
        media.Status.Should().Be(MediaStatus.Pending);
    }

    [Fact]
    public void MarkFailed_ForReadyMedia_ThrowsInvalidOperationException()
    {
        Media media = CreateProcessingMedia();
        media.MarkReady(4321);

        Action act = media.MarkFailed;

        act.Should().Throw<InvalidOperationException>();
        media.Status.Should().Be(MediaStatus.Ready);
    }

    private static Media CreateProcessingMedia()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234, Now);
        media.StartProcessing(1234, "image/png");

        return media;
    }
}
