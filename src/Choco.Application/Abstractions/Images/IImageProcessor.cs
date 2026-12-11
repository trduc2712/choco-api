using Choco.SharedKernel.Results;

namespace Choco.Application.Abstractions.Images;

public interface IImageProcessor
{
    Result<IReadOnlyList<ImageVariant>> CreateVariants(
        byte[] original, IReadOnlyList<int> widths, CancellationToken cancellationToken);
}
