namespace Choco.Contract.MediaItems;

/// <summary>An image as its owner sees it.</summary>
/// <param name="Id">The image's id.</param>
/// <param name="Status">Where the image stands: pending, processing, ready or failed.</param>
/// <example>{"id":"00000000-0000-0000-0000-000000000001","status":"pending"}</example>
public sealed record MediaResponse(Guid Id, string Status);
