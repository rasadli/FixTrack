using FixTrack.Api.Auth;
using FixTrack.Application.Common;
using FixTrack.Application.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FixTrack.Api.Controllers;

// FR-08: the manager's overview of open, overdue and flagged work.
[ApiController]
[Route("api/v1/dashboard")]
[Produces("application/json")]
[Authorize(Roles = RoleNames.Manager)]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ApiResponse<DashboardResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Ok(ApiResponses.Ok("Dashboard retrieved.", await dashboard.GetAsync(cancellationToken)));
}
