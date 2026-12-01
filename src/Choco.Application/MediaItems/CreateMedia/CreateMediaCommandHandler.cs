using Choco.Application.Abstractions.Authentication;
using Choco.Application.Abstractions.Messaging;
using Choco.Application.Abstractions.Storage;
using Choco.Contract.MediaItems;
using Choco.Domain.MediaItems;
using Choco.Domain.Primitives.Persistence;
using Choco.SharedKernel.Results;

namespace Choco.Application.MediaItems.CreateMedia;

internal sealed class CreateMediaCommandHandler(
    ICurrentUser currentUser,
    IMediaRepository mediaRepository,
    IUnitOfWork unitOfWork,
    IObjectStorage objectStorage,
    TimeProvider timeProvider) : ICommandHandler<CreateMediaCommand, CreatedMediaResponse>
{
    private static readonly TimeSpan UploadUrlLifetime = TimeSpan.FromMinutes(10);

    public async Task<Result<CreatedMediaResponse>> Handle(
        CreateMediaCommand command, CancellationToken cancellationToken)
    {
        Result<Guid> owner = await currentUser.GetIdAsync(cancellationToken);
        if (owner.IsFailure)
        {
            return Result<CreatedMediaResponse>.Failure(owner.Error);
        }

        Media media = Media.Create(owner.Value, command.ContentType, command.Size, timeProvider.GetUtcNow());

        mediaRepository.Add(media);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        Uri uploadUrl = await objectStorage.CreateUploadUrlAsync(
            media.StorageToken, media.ContentType, media.Size, UploadUrlLifetime, cancellationToken);

        return Result<CreatedMediaResponse>.Success(new CreatedMediaResponse(media.Id, uploadUrl.AbsoluteUri));
    }
}
