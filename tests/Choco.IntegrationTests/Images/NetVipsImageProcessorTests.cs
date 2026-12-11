using Choco.Application.Abstractions.Images;
using Choco.Domain.MediaItems;
using Choco.Infrastructure.Images;
using Choco.SharedKernel.Results;

using NetVips;

namespace Choco.IntegrationTests.Images;

public sealed class NetVipsImageProcessorTests
{
    private const int LandscapeWidth = 2000;
    private const int LandscapeHeight = 1500;

    private readonly NetVipsImageProcessor _processor = new();

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".png")]
    [InlineData(".webp")]
    public void SupportedImage_IsEncodedAsWebpAtEachWidth(string format)
    {
        byte[] original = CreateImage(LandscapeWidth, LandscapeHeight, format);

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(variant => variant.Width).Should().Equal(Media.VariantWidths);
        foreach (ImageVariant variant in result.Value)
        {
            Image.FindLoadBuffer(variant.Content).Should().Be("VipsForeignLoadWebpBuffer");
            using Image image = Image.NewFromBuffer(variant.Content);
            image.Width.Should().Be(variant.Width);
            image.Height.Should().Be(variant.Width * LandscapeHeight / LandscapeWidth);
        }
    }

    [Fact]
    public void SmallImage_IsNotUpscaled()
    {
        byte[] original = CreateImage(500, 400, ".jpg");

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(ReadSize).Should().Equal((320, 256), (500, 400), (500, 400));
    }

    [Fact]
    public void RotatedJpeg_IsTurnedUpright()
    {
        byte[] original = CreateRotatedJpeg(400, 200);

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(ReadSize).Should().AllBeEquivalentTo((200, 400));
    }

    [Fact]
    public void Variants_HaveNoMetadata()
    {
        byte[] original = CreateRotatedJpeg(400, 200);

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.IsSuccess.Should().BeTrue();
        foreach (ImageVariant variant in result.Value)
        {
            using Image image = Image.NewFromBuffer(variant.Content);
            image.GetFields().Should().NotContain(["exif-data", "xmp-data", "icc-profile-data", "orientation"]);
        }
    }

    [Fact]
    public void AnimatedImage_KeepsFirstFrame()
    {
        using Image frames = Image.Black(100, 300, bands: 3);
        using Image animated = frames.Mutate(image => image.Set(GValue.GIntType, "page-height", 100));
        byte[] original = animated.WebpsaveBuffer();

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(ReadSize).Should().AllBeEquivalentTo((100, 100));
    }

    [Theory]
    [InlineData(".gif")]
    [InlineData(".tif")]
    public void OtherImageFormat_IsRefused(string format)
    {
        byte[] original = CreateImage(100, 100, format);

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.Error.Should().Be(ImageErrors.UnsupportedFormat);
    }

    [Fact]
    public void FileThatIsNotAnImage_IsRefused()
    {
        byte[] original = "content"u8.ToArray();

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.Error.Should().Be(ImageErrors.UnsupportedFormat);
    }

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".png")]
    [InlineData(".webp")]
    public void TruncatedImage_IsRefused(string format)
    {
        byte[] image = CreateImage(LandscapeWidth, LandscapeHeight, format);
        byte[] original = image[..(image.Length / 2)];

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.Error.Should().Be(ImageErrors.Unreadable);
    }

    [Theory]
    [InlineData(Media.MaxSide, 1)]
    [InlineData(1, Media.MaxSide)]
    [InlineData(8000, (int)(Media.MaxPixels / 8000))]
    public void ImageAtTheLimit_IsAccepted(int width, int height)
    {
        byte[] original = CreateImage(width, height, ".png");

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(Media.MaxSide + 1, 1)]
    [InlineData(1, Media.MaxSide + 1)]
    [InlineData(8000, (int)(Media.MaxPixels / 8000) + 1)]
    public void ImagePastTheLimit_IsRefused(int width, int height)
    {
        byte[] original = CreateImage(width, height, ".png");

        Result<IReadOnlyList<ImageVariant>> result = Process(original);

        result.Error.Should().Be(ImageErrors.TooLarge);
    }

    [Fact]
    public void CancelledProcessing_Throws()
    {
        byte[] original = CreateImage(LandscapeWidth, LandscapeHeight, ".jpg");

        Action act = () => _processor.CreateVariants(original, Media.VariantWidths, new CancellationToken(true));

        act.Should().Throw<OperationCanceledException>();
    }

    private Result<IReadOnlyList<ImageVariant>> Process(byte[] original)
    {
        return _processor.CreateVariants(original, Media.VariantWidths, TestContext.Current.CancellationToken);
    }

    private static byte[] CreateImage(int width, int height, string format)
    {
        using Image coordinates = Image.Xyz(width, height);
        using Image band = coordinates[0].Cast(Enums.BandFormat.Uchar);
        using Image image = band.Bandjoin(band, band);

        return image.WriteToBuffer(format);
    }

    private static byte[] CreateRotatedJpeg(int width, int height)
    {
        using Image image = Image.Black(width, height, bands: 3);
        using Image rotated = image.Mutate(mutable => mutable.Set(GValue.GIntType, "orientation", 6));

        return rotated.JpegsaveBuffer();
    }

    private static (int Width, int Height) ReadSize(ImageVariant variant)
    {
        using Image image = Image.NewFromBuffer(variant.Content);

        return (image.Width, image.Height);
    }
}
