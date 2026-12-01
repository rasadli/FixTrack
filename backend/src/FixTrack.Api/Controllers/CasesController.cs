using System.Globalization;
using FixTrack.Api.Auth;
using FixTrack.Application.Cases;
using FixTrack.Application.Cases.Contracts;
using FixTrack.Application.Common;
using FixTrack.Domain.Cases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FixTrack.Api.Controllers;

[ApiController]
[Route("api/v1/cases")]
[Produces("application/json")]
[ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
public sealed class CasesController(ICaseService cases, IAssessmentService assessments) : ControllerBase
{
    private const int DefaultPage = 1;
    private const int DefaultPerPage = 10;
    private const int MaxPerPage = 50;

    // GET /cases?status=&q=&trackingCode=&assignedToMe=&page=&perPage= (FR-05). Newest first.
    [HttpGet]
    [ProducesResponseType<PagedApiResponse<CaseSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? q,
        [FromQuery] string? trackingCode,
        [FromQuery] string? assignedToMe,
        [FromQuery] string? page,
        [FromQuery] string? perPage,
        CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();
        var statusFilter = ParseStatus(status, errors);
        var mine = ParseBool(assignedToMe, nameof(assignedToMe), errors);
        var pageNumber = ParseInt(page, nameof(page), DefaultPage, 1, int.MaxValue, errors);
        var pageSize = ParseInt(perPage, nameof(perPage), DefaultPerPage, 1, MaxPerPage, errors);
        if (q?.Length > 100)
        {
            errors.Add(new FieldError("q", "q must be at most 100 characters."));
        }

        if (errors.Count > 0)
        {
            return BadRequest(ApiErrors.Validation(errors));
        }

        var filter = new CaseFilter(statusFilter, q, trackingCode, mine, pageNumber, pageSize);
        var (items, total) = await cases.ListAsync(filter, CurrentUserId, cancellationToken);
        return Ok(ApiResponses.Paged("Cases retrieved.", items, total, pageNumber, pageSize));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<CaseResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var found = await cases.GetAsync(id, cancellationToken);
        return found is null ? CaseNotFound() : Ok(ApiResponses.Ok("Case retrieved.", found));
    }

    // FR-02: the case starts as Received with a new tracking code.
    [HttpPost]
    [Authorize(Roles = RoleNames.FrontDeskOrManager)]
    [Consumes("application/json")]
    [ProducesResponseType<ApiResponse<CaseResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(CaseRequest request, CancellationToken cancellationToken)
    {
        var result = await cases.CreateAsync(request, CurrentUserId, cancellationToken);
        return result.Kind == CaseResultKind.Ok
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, ApiResponses.Ok("Case created.", result.Value))
            : ToActionResult(result, "");
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = RoleNames.FrontDeskOrManager)]
    [Consumes("application/json")]
    [ProducesResponseType<ApiResponse<CaseResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, CaseRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await cases.UpdateAsync(id, request, cancellationToken), "Case updated.");

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = RoleNames.Manager)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await cases.DeleteAsync(id, cancellationToken)
            ? Ok(ApiResponses.Ok<object>("Case deleted.", null))
            : CaseNotFound();

    // FR-03: every change is kept in statusHistory with the user and time.
    [HttpPost("{id:guid}/status")]
    [Consumes("application/json")]
    [ProducesResponseType<ApiResponse<CaseResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await cases.ChangeStatusAsync(id, request, CurrentUserId, cancellationToken), "Status updated.");

    // FR-07: records the outcome and closing time.
    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = RoleNames.FrontDeskOrManager)]
    [Consumes("application/json")]
    [ProducesResponseType<ApiResponse<CaseResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Close(Guid id, CloseCaseRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await cases.CloseAsync(id, request, CurrentUserId, cancellationToken), "Case closed.");

    // FR-04, FR-09–12: asks the AI service for a range; an estimate outside it needs an explanation and is flagged.
    [HttpPut("{id:guid}/assessment")]
    [Authorize(Roles = RoleNames.TechnicianOrManager)]
    [Consumes("application/json")]
    [ProducesResponseType<ApiResponse<CaseResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveAssessment(Guid id, AssessmentRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await assessments.SaveAssessmentAsync(id, request, CurrentUserId, cancellationToken));

    // FR-13: a manager approves or rejects a flagged estimate.
    [HttpPost("{id:guid}/review")]
    [Authorize(Roles = RoleNames.Manager)]
    [Consumes("application/json")]
    [ProducesResponseType<ApiResponse<CaseResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Review(Guid id, ReviewRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await assessments.ReviewAsync(id, request, CurrentUserId, cancellationToken));

    // Every action here requires a token, so the id claim is always present.
    private Guid CurrentUserId => User.GetUserId() ?? throw new InvalidOperationException("Signed-in user has no id claim.");

    private IActionResult ToActionResult(CaseResult<CaseResponse> result, string message) => result.Kind switch
    {
        CaseResultKind.Ok => Ok(ApiResponses.Ok(message, result.Value)),
        CaseResultKind.NotFound => CaseNotFound(),
        CaseResultKind.Invalid => BadRequest(ApiErrors.Validation(result.Errors)),
        _ => Conflict(ApiErrors.Conflict(result.Message!))
    };

    private IActionResult ToActionResult(CaseResult<CaseChange> result) => result.Kind switch
    {
        CaseResultKind.Ok => Ok(ApiResponses.Ok(result.Value!.Message, result.Value.Case)),
        CaseResultKind.NotFound => CaseNotFound(),
        CaseResultKind.Invalid => BadRequest(ApiErrors.Validation(result.Errors)),
        _ => Conflict(ApiErrors.Conflict(result.Message!))
    };

    private NotFoundObjectResult CaseNotFound() => NotFound(ApiErrors.NotFound(Messages.CaseNotFound));

    private static CaseStatus? ParseStatus(string? raw, List<FieldError> errors)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        if (Enum.GetNames<CaseStatus>().Contains(raw, StringComparer.Ordinal))
        {
            return Enum.Parse<CaseStatus>(raw);
        }

        errors.Add(new FieldError("status", $"status must be one of: {string.Join(", ", Enum.GetNames<CaseStatus>())}."));
        return null;
    }

    private static bool ParseBool(string? raw, string field, List<FieldError> errors)
    {
        switch (raw)
        {
            case null or "":
            case "false":
                return false;
            case "true":
                return true;
            default:
                errors.Add(new FieldError(field, $"{field} must be true or false."));
                return false;
        }
    }

    private static int ParseInt(string? raw, string field, int defaultValue, int min, int max, List<FieldError> errors)
    {
        if (raw is null)
        {
            return defaultValue;
        }

        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max)
        {
            return value;
        }

        errors.Add(new FieldError(field, max == int.MaxValue
            ? $"{field} must be an integer greater than or equal to {min}."
            : $"{field} must be an integer between {min} and {max}."));
        return defaultValue;
    }
}
