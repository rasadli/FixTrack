using FixTrack.Api.Auth;
using FixTrack.Application.Common;
using FixTrack.Application.Users;
using FixTrack.Domain.Users;
using FixTrack.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Produces("application/json")]
[Authorize(Roles = RoleNames.FrontDeskOrManager)]
public sealed class UsersController(FixTrackDbContext db) : ControllerBase
{
    // GET /api/v1/users?role=Technician fills the "assign technician" dropdown.
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<UserResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List([FromQuery] string? role, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();

        if (!string.IsNullOrEmpty(role))
        {
            // Names only: Enum.TryParse would also accept "1".
            if (!Enum.GetNames<UserRole>().Contains(role, StringComparer.Ordinal) ||
                !Enum.TryParse<UserRole>(role, out var parsed))
            {
                return BadRequest(ApiErrors.Validation(
                    [new FieldError("role", $"role must be one of: {string.Join(", ", Enum.GetNames<UserRole>())}.")]));
            }

            query = query.Where(user => user.Role == parsed);
        }

        var users = await query.OrderBy(user => user.Name).ToListAsync(cancellationToken);
        return Ok(ApiResponses.Ok("Users retrieved.", users.Select(UserResponse.From).ToList()));
    }
}
