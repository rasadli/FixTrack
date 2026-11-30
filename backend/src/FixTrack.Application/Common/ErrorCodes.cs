namespace FixTrack.Application.Common;

public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN"; // signed in, but the role is not allowed
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT"; // the case's current state does not allow the change (e.g. it is closed)
    public const string TooManyRequests = "TOO_MANY_REQUESTS";
    public const string MethodNotAllowed = "METHOD_NOT_ALLOWED";
    public const string UnsupportedMediaType = "UNSUPPORTED_MEDIA_TYPE";
    public const string InternalError = "INTERNAL_ERROR";
}
