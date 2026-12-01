using FixTrack.Application.Security;

namespace FixTrack.Api.Auth;

// Default notifier: writes the alert to the log. The Telegram notifier (Day 7) replaces this registration.
public sealed class LoggingSecurityAlertNotifier(ILogger<LoggingSecurityAlertNotifier> logger) : ISecurityAlertNotifier
{
    public Task NotifyAsync(SecurityAlert alert, CancellationToken cancellationToken)
    {
        logger.LogWarning("[SECURITY] {Title}: {Message}", alert.Title, alert.Message);
        return Task.CompletedTask;
    }
}
