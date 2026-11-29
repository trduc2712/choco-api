using Choco.Application.Abstractions.Auditing;
using Choco.Contract.MediaItems;
using Choco.Domain.AuditLogs;
using Choco.SharedKernel.Results;

namespace Choco.Application.MediaItems.CreateMedia;

internal sealed class CreateMediaCommandAuditDescriber : IAuditDescriber<CreateMediaCommand, Result<CreatedMediaResponse>>
{
    public Task<AuditDescription> DescribeAsync(
        CreateMediaCommand request, Result<CreatedMediaResponse> response, CancellationToken cancellationToken)
    {
        return Task.FromResult(new AuditDescription(
            AuditAction.MediaCreated, AuditTargetType.Media, response.Value.MediaId));
    }
}
