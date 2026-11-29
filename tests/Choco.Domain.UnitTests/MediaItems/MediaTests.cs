using Choco.Domain.MediaItems;

namespace Choco.Domain.UnitTests.MediaItems;

public sealed class MediaTests
{
    private static readonly Guid OwnerId = new("8d2e4f71-3b9a-4c05-a6d8-1e7f9c2b4a63");

    [Fact]
    public void Create_WithValidData_ReturnsPendingMediaWithThatData()
    {
        Media media = Media.Create(OwnerId, "image/png", 1234);

        media.Id.Version.Should().Be(7);
        media.OwnerId.Should().Be(OwnerId);
        media.ContentType.Should().Be("image/png");
        media.Size.Should().Be(1234);
        media.Status.Should().Be(MediaStatus.Pending);
        media.StorageToken.Should().MatchRegex($"^[a-z2-7]{{{Media.StorageTokenLength}}}$");
    }

    [Fact]
    public void Create_Twice_ReturnsDifferentStorageTokens()
    {
        Media first = Media.Create(OwnerId, "image/png", 1234);

        Media second = Media.Create(OwnerId, "image/png", 1234);

        second.StorageToken.Should().NotBe(first.StorageToken);
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("image/webp")]
    public void Create_WithAllowedContentType_ReturnsMediaWithThatContentType(string contentType)
    {
        Media media = Media.Create(OwnerId, contentType, 1234);

        media.ContentType.Should().Be(contentType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("image/gif")]
    public void Create_WithContentTypeNotAllowed_ThrowsArgumentException(string? contentType)
    {
        Func<Media> act = () => Media.Create(OwnerId, contentType!, 1234);

        act.Should().Throw<ArgumentException>().WithParameterName("contentType");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(Media.MaxSize)]
    public void Create_WithSizeAtLimit_ReturnsMediaWithThatSize(long size)
    {
        Media media = Media.Create(OwnerId, "image/png", size);

        media.Size.Should().Be(size);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(Media.MaxSize + 1)]
    public void Create_WithSizeOutsideLimits_ThrowsArgumentOutOfRangeException(long size)
    {
        Func<Media> act = () => Media.Create(OwnerId, "image/png", size);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("size");
    }

    [Fact]
    public void Create_WithEmptyOwnerId_ThrowsArgumentException()
    {
        Func<Media> act = () => Media.Create(Guid.Empty, "image/png", 1234);

        act.Should().Throw<ArgumentException>().WithParameterName("ownerId");
    }
}
