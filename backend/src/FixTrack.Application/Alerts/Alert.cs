namespace FixTrack.Application.Alerts;

public enum AlertKind
{
    Security,
    Review,
    Ai
}

public sealed record Alert(AlertKind Kind, string Text, DateTimeOffset At);

public interface IAlertNotifier
{
    // Must return immediately and never throw: alerts are sent in the background, so a slow or
    // unreachable Telegram never delays or breaks a request.
    void Notify(Alert alert);
}
