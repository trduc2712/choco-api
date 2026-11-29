using Choco.Contract.MediaItems;
using Choco.Domain.MediaItems;

using FluentValidation;

namespace Choco.Application.MediaItems.CreateMedia;

internal sealed class CreateMediaCommandValidator : AbstractValidator<CreateMediaCommand>
{
    public CreateMediaCommandValidator()
    {
        RuleFor(command => command.ContentType)
            .Must(contentType => Media.AllowedContentTypes.Contains(contentType))
            .WithMessage($"'{{PropertyName}}' must be one of: {string.Join(", ", Media.AllowedContentTypes)}.");

        RuleFor(command => command.Size).InclusiveBetween(1, Media.MaxSize);
    }
}
