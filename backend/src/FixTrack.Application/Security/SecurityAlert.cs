namespace FixTrack.Application.Security;

// Sent to the team's monitoring channel; the Telegram notifier replaces the log-only one later.
public sealed record SecurityAlert(string Title, string Message, DateTimeOffset At);
