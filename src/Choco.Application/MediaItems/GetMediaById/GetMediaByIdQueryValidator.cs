using Choco.Contract.MediaItems;

using FluentValidation;

namespace Choco.Application.MediaItems.GetMediaById;

internal sealed class GetMediaByIdQueryValidator : AbstractValidator<GetMediaByIdQuery>
{
    public GetMediaByIdQueryValidator()
    {
        RuleFor(query => query.Id).NotEmpty();
    }
}
