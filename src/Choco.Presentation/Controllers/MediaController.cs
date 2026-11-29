using Asp.Versioning;

using Choco.Contract.MediaItems;
using Choco.Presentation.Abstractions;
using Choco.Presentation.RateLimiting;
using Choco.SharedKernel.Results;

using MediatR;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Choco.Presentation.Controllers;

/// <summary>
/// Images that users upload.
/// </summary>
[Route("api/v{version:apiVersion}/media")]
[ApiVersion(1.0)]
public sealed class MediaController : ApiController
{
    public MediaController(ISender sender) : base(sender) { }

    /// <summary>
    /// Starts an image upload.
    /// </summary>
    /// <remarks>
    /// Any signed-in user may call it. It creates a pending image owned by the caller and returns an address to send the file to.
    /// Send the file to that address with PUT, with the declared content type and exactly the declared size, within 10 minutes;
    /// any other content type or size is refused. Sending the same body twice creates two images.
    /// A caller may start 40 uploads per day, refused requests included. Over the limit, the response is 429 and its
    /// Retry-After header says how many seconds to wait.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <param name="command">The content type and size of the file to upload.</param>
    /// <response code="201">The image was created; the Location header points to it.</response>
    /// <response code="400">The content type is not allowed or the size is out of range; errors lists the fields.</response>
    /// <response code="401">The request has no valid session token, or the caller's account is deleted.</response>
    /// <response code="403">The caller's account is suspended; the response carries the reason.</response>
    /// <response code="429">The caller started too many uploads; wait the number of seconds in the Retry-After header.</response>
    [HttpPost]
    [MediaUploadLimit]
    [ProducesResponseType(typeof(CreatedMediaResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Create([FromBody] CreateMediaCommand command, CancellationToken cancellationToken)
    {
        Result<CreatedMediaResponse> result = await Sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { version = RouteData.Values["version"], id = result.Value.MediaId }, result.Value)
            : HandleFailure(result);
    }

    /// <summary>
    /// Gets an image the caller uploaded.
    /// </summary>
    /// <remarks>
    /// Only the user who uploaded the image may read it; another user's image is not found.
    /// </remarks>
    /// <param name="id" example="00000000-0000-0000-0000-000000000001">The image's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The image and its status.</response>
    /// <response code="400">The id is empty; errors lists the field.</response>
    /// <response code="401">The request has no valid session token, or the caller's account is deleted.</response>
    /// <response code="404">The caller has no image with this id.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(MediaResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        Result<MediaResponse> result = await Sender.Send(new GetMediaByIdQuery(id), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }
}
