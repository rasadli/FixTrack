using FixTrack.Application.Common;

namespace FixTrack.Application.Cases;

public enum CaseResultKind
{
    Ok,
    NotFound,
    Invalid,
    Conflict
}

// Outcome of a case command; the controller turns it into 200/404/400/409.
public sealed record CaseResult<T>(CaseResultKind Kind, T? Value, IReadOnlyList<FieldError> Errors, string? Message)
{
    public static CaseResult<T> Ok(T value) => new(CaseResultKind.Ok, value, [], null);

    public static CaseResult<T> NotFound() => new(CaseResultKind.NotFound, default, [], null);

    public static CaseResult<T> Invalid(IReadOnlyList<FieldError> errors) => new(CaseResultKind.Invalid, default, errors, null);

    public static CaseResult<T> Invalid(string field, string message) => Invalid([new FieldError(field, message)]);

    public static CaseResult<T> Conflict(string message) => new(CaseResultKind.Conflict, default, [], message);
}
