using Choco.Application.Abstractions.Authentication;
using Choco.Application.Abstractions.Messaging;
using Choco.Contract.MediaItems;
using Choco.Domain.MediaItems;
using Choco.SharedKernel.Results;

namespace Choco.Application.MediaItems.GetMediaById;

internal sealed class GetMediaByIdQueryHandler(ICurrentUser currentUser, IMediaRepository mediaRepository)
    : IQueryHandler<GetMediaByIdQuery, MediaResponse>
{
    public async Task<Result<MediaResponse>> Handle(GetMediaByIdQuery query, CancellationToken cancellationToken)
    {
        Result<Guid> caller = await currentUser.GetIdAsync(cancellationToken);
        if (caller.IsFailure)
        {
            return Result<MediaResponse>.Failure(caller.Error);
        }

        Media? media = await mediaRepository.GetByIdForReadAsync(query.Id, cancellationToken);
        if (media is null || media.OwnerId != caller.Value)
        {
            return Result<MediaResponse>.Failure(MediaErrors.NotFound);
        }

        return Result<MediaResponse>.Success(new MediaResponse(media.Id, media.Status.ToString().ToLowerInvariant()));
    }
}
