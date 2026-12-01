using Choco.SharedKernel.Results;

namespace Choco.Domain.MediaItems;

public static class MediaErrors
{
    public static readonly Error NotFound = Error.NotFound("Media.NotFound", "The media was not found.");
    public static readonly Error Failed = Error.Conflict("Media.Failed", "The upload failed and cannot be completed.");
    public static readonly Error UploadExpired = Error.Gone(
        "Media.UploadExpired", "The time to upload the file has passed. Start a new upload.");
    public static readonly Error NotUploaded = Error.Conflict("Media.NotUploaded", "No file was uploaded for this media.");
    public static readonly Error UploadRejected = Error.UnprocessableContent(
        "Media.UploadRejected", "The uploaded file does not have the declared size and content type.");
}
