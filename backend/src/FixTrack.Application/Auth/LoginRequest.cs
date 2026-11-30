namespace FixTrack.Application.Auth;

// Nullable so a missing field is reported as a validation error instead of a JSON binding error.
public sealed record LoginRequest(string? Email, string? Password);
