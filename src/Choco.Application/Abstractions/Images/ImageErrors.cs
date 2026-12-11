using Choco.SharedKernel.Results;

namespace Choco.Application.Abstractions.Images;

public static class ImageErrors
{
    public static readonly Error Unreadable = Error.Failure("Image.Unreadable", "The image could not be read.");
    public static readonly Error UnsupportedFormat = Error.Failure(
        "Image.UnsupportedFormat", "The image is not a JPEG, PNG or WebP file.");
    public static readonly Error TooLarge = Error.Failure("Image.TooLarge", "The image has too many pixels.");
}
