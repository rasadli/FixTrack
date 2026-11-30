using FixTrack.Application.Users;

namespace FixTrack.Application.Auth;

public sealed record LoginResponse(string Token, DateTimeOffset ExpiresAt, UserResponse User);
