using FixTrack.Api.Auth;
using FixTrack.Application.Auth;
using FixTrack.Application.Common;
using FixTrack.Application.Security;
using FixTrack.Application.Users;
using FixTrack.Domain.Users;
using FixTrack.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public sealed class AuthController(
    FixTrackDbContext db,
    IPasswordHasher<User> passwordHasher,
    JwtTokenService tokens,
    FailedSignInMonitor failedSignIns) : ControllerBase
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";
    private const int MaxEmailLength = 254;
    private const int MaxPasswordLength = 128;

    // Checked when the email is unknown, so both failure paths take about the same time.
    private static readonly User UnknownUser = new() { Name = "", Email = "", Role = UserRole.FrontDesk };
    private static readonly Lazy<string> UnknownUserHash = new(() =>
        new PasswordHasher<User>().HashPassword(UnknownUser, Guid.NewGuid().ToString()));

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return BadRequest(ApiErrors.Validation(errors));
        }

        var email = request.Email!.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(candidate => candidate.Email == email, cancellationToken);

        var result = user is null
            ? passwordHasher.VerifyHashedPassword(UnknownUser, UnknownUserHash.Value, request.Password!)
            : passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password!);

        if (user is null || result == PasswordVerificationResult.Failed)
        {
            await failedSignIns.RecordFailureAsync(HttpContext.Connection.RemoteIpAddress?.ToString());
            return Unauthorized(ApiErrors.Unauthorized(InvalidCredentialsMessage));
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password!);
            await db.SaveChangesAsync(cancellationToken);
        }

        var token = tokens.Issue(user);
        return Ok(ApiResponses.Ok("Signed in.", new LoginResponse(token.Token, token.ExpiresAt, UserResponse.From(user))));
    }

    [HttpGet("me")]
    [ProducesResponseType<ApiResponse<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        // Read from the database, so a deleted account or changed role shows up immediately.
        var userId = User.GetUserId();
        var user = userId is null
            ? null
            : await db.Users.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);

        return user is null
            ? Unauthorized(ApiErrors.Unauthorized("The account for this token no longer exists."))
            : Ok(ApiResponses.Ok("Current user.", UserResponse.From(user)));
    }

    private static List<FieldError> Validate(LoginRequest request)
    {
        var errors = new List<FieldError>();

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors.Add(new FieldError("email", "email is required."));
        }
        else if (request.Email.Trim().Length > MaxEmailLength)
        {
            errors.Add(new FieldError("email", $"email must be at most {MaxEmailLength} characters."));
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors.Add(new FieldError("password", "password is required."));
        }
        else if (request.Password.Length > MaxPasswordLength)
        {
            errors.Add(new FieldError("password", $"password must be at most {MaxPasswordLength} characters."));
        }

        return errors;
    }
}
