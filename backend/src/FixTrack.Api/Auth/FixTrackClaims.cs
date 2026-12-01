using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FixTrack.Api.Auth;

// Claim names inside the token. Inbound claim mapping is off, so these are what controllers see.
public static class FixTrackClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string Name = JwtRegisteredClaimNames.Name;
    public const string Email = JwtRegisteredClaimNames.Email;
    public const string Role = "role";

    public static Guid? GetUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(UserId), out var id) ? id : null;
}
