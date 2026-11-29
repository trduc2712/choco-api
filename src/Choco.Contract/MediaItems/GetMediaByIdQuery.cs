using Choco.Contract.Abstractions.Messaging;

namespace Choco.Contract.MediaItems;

public sealed record GetMediaByIdQuery(Guid Id) : IQuery<MediaResponse>;
