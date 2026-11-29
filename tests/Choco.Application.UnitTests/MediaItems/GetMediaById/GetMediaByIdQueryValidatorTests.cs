using Choco.Application.MediaItems.GetMediaById;
using Choco.Contract.MediaItems;

using FluentValidation.TestHelper;

namespace Choco.Application.UnitTests.MediaItems.GetMediaById;

public sealed class GetMediaByIdQueryValidatorTests
{
    private readonly GetMediaByIdQueryValidator _validator = new();

    [Fact]
    public void Validate_WithId_HasNoErrors()
    {
        GetMediaByIdQuery query = new(Guid.Parse("00000000-0000-0000-0000-000000000001"));

        TestValidationResult<GetMediaByIdQuery> result = _validator.TestValidate(query);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_WithEmptyId_HasIdError()
    {
        GetMediaByIdQuery query = new(Guid.Empty);

        TestValidationResult<GetMediaByIdQuery> result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(q => q.Id).Only();
    }
}
