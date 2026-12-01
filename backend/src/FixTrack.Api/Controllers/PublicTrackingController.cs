using FixTrack.Api.Extensions;
using FixTrack.Application.Cases;
using FixTrack.Application.Cases.Contracts;
using FixTrack.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FixTrack.Api.Controllers;

// FR-06: customers check their case with the tracking code from the receipt. No customer data or staff names.
[ApiController]
[AllowAnonymous]
[Route("api/v1/public/track")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitingExtensions.PublicTrackingPolicy)]
public sealed class PublicTrackingController(ICaseService cases) : ControllerBase
{
    [HttpGet("{trackingCode}")]
    [ProducesResponseType<ApiResponse<PublicTrackingResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Track(string trackingCode, CancellationToken cancellationToken)
    {
        var found = trackingCode.Length <= 16 ? await cases.TrackAsync(trackingCode, cancellationToken) : null;
        return found is null
            ? NotFound(ApiErrors.NotFound("No case found for this tracking code."))
            : Ok(ApiResponses.Ok("Case status retrieved.", found));
    }
}
