namespace Choco.Contract.MediaItems;

/// <summary>The image that is waiting for its file.</summary>
/// <param name="MediaId">The image's id.</param>
/// <param name="UploadUrl">The address to send the file to with PUT and the declared Content-Type, valid for 10 minutes.</param>
/// <example>{"mediaId":"00000000-0000-0000-0000-000000000001","uploadUrl":"https://example.com/upload"}</example>
public sealed record CreatedMediaResponse(Guid MediaId, string UploadUrl);
