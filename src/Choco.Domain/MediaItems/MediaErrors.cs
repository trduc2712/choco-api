using Choco.SharedKernel.Results;

namespace Choco.Domain.MediaItems;

public static class MediaErrors
{
    public static readonly Error NotFound = Error.NotFound("Media.NotFound", "The media was not found.");
}
