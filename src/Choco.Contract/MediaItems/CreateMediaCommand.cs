using Choco.Contract.Abstractions.Messaging;

namespace Choco.Contract.MediaItems;

/// <summary>
/// An image to upload.
/// </summary>
/// <param name="ContentType">The image's content type: image/jpeg, image/png or image/webp.</param>
/// <param name="Size">The file's size in bytes, from 1 to 10485760. The uploaded file must be exactly this size.</param>
/// <example>{ "contentType": "image/webp", "size": 1024 }</example>
public sealed record CreateMediaCommand(string ContentType, long Size) : ICommand<CreatedMediaResponse>;
