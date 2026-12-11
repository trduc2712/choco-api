using Choco.Application.Abstractions.Images;
using Choco.Domain.MediaItems;
using Choco.SharedKernel.Results;

using NetVips;

namespace Choco.Infrastructure.Images;

internal sealed class NetVipsImageProcessor : IImageProcessor
{
    private const int Quality = 80;
    private const string LoadOptions = "[fail_on=truncated]";

    private static readonly string[] AllowedLoaders = ["VipsForeignLoadJpeg", "VipsForeignLoadPng", "VipsForeignLoadWebp"];

    static NetVipsImageProcessor()
    {
        NetVips.NetVips.Concurrency = 1;
        Cache.Max = 0;
        Cache.MaxMem = 0;
        Cache.MaxFiles = 0;

        Operation.Block("VipsForeignLoad", true);

        foreach (string loader in AllowedLoaders)
        {
            Operation.Block(loader, false);
        }
    }

    public Result<IReadOnlyList<ImageVariant>> CreateVariants(
        byte[] original, IReadOnlyList<int> widths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentOutOfRangeException.ThrowIfZero(widths.Count);

        if (Image.FindLoadBuffer(original) is null)
        {
            return Result<IReadOnlyList<ImageVariant>>.Failure(ImageErrors.UnsupportedFormat);
        }

        try
        {
            using (Image header = Image.NewFromBuffer(original, access: Enums.Access.Sequential))
            {
                if (header.Width > Media.MaxSide
                    || header.Height > Media.MaxSide
                    || (long)header.Width * header.Height > Media.MaxPixels)
                {
                    return Result<IReadOnlyList<ImageVariant>>.Failure(ImageErrors.TooLarge);
                }
            }

            using Image largest = Thumbnail(original, widths.Max(), cancellationToken);

            List<ImageVariant> variants = [];

            foreach (int width in widths)
            {
                cancellationToken.ThrowIfCancellationRequested();

                using Image variant = largest.ThumbnailImage(width, height: Media.MaxSide, size: Enums.Size.Down);

                variants.Add(new ImageVariant(width, variant.WebpsaveBuffer(q: Quality, keep: Enums.ForeignKeep.None)));
            }

            return Result<IReadOnlyList<ImageVariant>>.Success(variants);
        }
        catch (VipsException)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Result<IReadOnlyList<ImageVariant>>.Failure(ImageErrors.Unreadable);
        }
    }

    private static Image Thumbnail(byte[] original, int width, CancellationToken cancellationToken)
    {
        using Image thumbnail = Image.ThumbnailBuffer(
            original,
            width,
            optionString: LoadOptions,
            height: Media.MaxSide,
            size: Enums.Size.Down,
            outputProfile: "srgb");

        thumbnail.SetProgress(null, cancellationToken);

        return thumbnail.CopyMemory();
    }
}
