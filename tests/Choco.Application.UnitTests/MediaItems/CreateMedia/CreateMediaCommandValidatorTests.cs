using Choco.Application.MediaItems.CreateMedia;
using Choco.Contract.MediaItems;
using Choco.Domain.MediaItems;

using FluentValidation.TestHelper;

namespace Choco.Application.UnitTests.MediaItems.CreateMedia;

public sealed class CreateMediaCommandValidatorTests
{
    private static readonly CreateMediaCommand ValidCommand = new("image/webp", 1024);

    private readonly CreateMediaCommandValidator _validator = new();

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("image/webp")]
    public void Validate_WithAllowedContentType_HasNoErrors(string contentType)
    {
        CreateMediaCommand command = ValidCommand with { ContentType = contentType };

        TestValidationResult<CreateMediaCommand> result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("image/gif")]
    [InlineData("IMAGE/WEBP")]
    public void Validate_WithOtherContentType_HasContentTypeError(string? contentType)
    {
        CreateMediaCommand command = ValidCommand with { ContentType = contentType! };

        TestValidationResult<CreateMediaCommand> result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.ContentType).Only();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(Media.MaxSize)]
    public void Validate_WithSizeAtALimit_HasNoErrors(long size)
    {
        CreateMediaCommand command = ValidCommand with { Size = size };

        TestValidationResult<CreateMediaCommand> result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(Media.MaxSize + 1)]
    public void Validate_WithSizeOutsideTheLimits_HasSizeError(long size)
    {
        CreateMediaCommand command = ValidCommand with { Size = size };

        TestValidationResult<CreateMediaCommand> result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.Size).Only();
    }
}
