using Choco.Application.Abstractions.Images;
using Choco.SharedKernel.Results;

namespace Choco.IntegrationTests.MediaItems;

public sealed class ImageProcessorHook(IImageProcessor inner) : IImageProcessor
{
    public Action? AfterCreateVariants { get; set; }

    public Result<IReadOnlyList<ImageVariant>> CreateVariants(
        byte[] original, IReadOnlyList<int> widths, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ImageVariant>> result = inner.CreateVariants(original, widths, cancellationToken);

        AfterCreateVariants?.Invoke();

        return result;
    }
}
