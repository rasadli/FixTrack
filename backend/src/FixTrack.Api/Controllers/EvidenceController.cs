using FixTrack.Api.Auth;
using FixTrack.Application.Cases;
using FixTrack.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FixTrack.Api.Controllers;

/// <summary>
/// Evidence for a case: photos of the device's condition, damaged parts, receipts or warranty papers.
/// Every staff role can list, view and add evidence; only a manager can delete it. Customers never see it.
/// </summary>
[ApiController]
[Route("api/v1/cases/{caseId:guid}/evidence")]
[Produces("application/json")]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
public sealed class EvidenceController(IEvidenceService evidence) : ControllerBase
{
    // The file limit plus room for the multipart framing and the note.
    private const long MaxRequestBytes = EvidenceValidator.MaxFileBytes + 64 * 1024;

    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<EvidenceResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(Guid caseId, CancellationToken cancellationToken)
    {
        var result = await evidence.ListAsync(caseId, cancellationToken);
        return result.Kind == CaseResultKind.Ok
            ? Ok(ApiResponses.Ok("Evidence retrieved.", result.Value))
            : CaseNotFound();
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType<ApiResponse<EvidenceResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add(Guid caseId, IFormFile? file, [FromForm] string? note, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(ApiErrors.Validation([new FieldError("file", "file is required.")]));
        }

        if (file.Length > EvidenceValidator.MaxFileBytes)
        {
            return BadRequest(ApiErrors.Validation(
                [new FieldError("file", $"file must be at most {EvidenceValidator.MaxFileBytes / (1024 * 1024)} MB.")]));
        }

        byte[] data;
        await using (var stream = file.OpenReadStream())
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await stream.CopyToAsync(buffer, cancellationToken);
            data = buffer.ToArray();
        }

        var userId = User.GetUserId() ?? throw new InvalidOperationException("Signed-in user has no id claim.");
        var result = await evidence.AddAsync(caseId, new EvidenceUpload(file.FileName, data, note), userId, cancellationToken);

        return result.Kind switch
        {
            CaseResultKind.Ok => CreatedAtAction(nameof(Download), new { caseId, evidenceId = result.Value!.Id },
                ApiResponses.Ok("Evidence added.", result.Value)),
            CaseResultKind.NotFound => CaseNotFound(),
            CaseResultKind.Invalid => BadRequest(ApiErrors.Validation(result.Errors)),
            _ => Conflict(ApiErrors.Conflict(result.Message!))
        };
    }

    [HttpGet("{evidenceId:guid}/file")]
    [Produces("image/jpeg", "image/png", "application/pdf", "application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(Guid caseId, Guid evidenceId, CancellationToken cancellationToken)
    {
        var found = await evidence.GetFileAsync(caseId, evidenceId, cancellationToken);
        if (found is null)
        {
            return EvidenceNotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(found.Data, found.ContentType, found.FileName);
    }

    [HttpDelete("{evidenceId:guid}")]
    [Authorize(Roles = RoleNames.Manager)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid caseId, Guid evidenceId, CancellationToken cancellationToken) =>
        await evidence.DeleteAsync(caseId, evidenceId, cancellationToken)
            ? Ok(ApiResponses.Ok<object>("Evidence deleted.", null))
            : EvidenceNotFound();

    private NotFoundObjectResult CaseNotFound() => NotFound(ApiErrors.NotFound(Messages.CaseNotFound));

    private NotFoundObjectResult EvidenceNotFound() => NotFound(ApiErrors.NotFound("Evidence not found."));
}
