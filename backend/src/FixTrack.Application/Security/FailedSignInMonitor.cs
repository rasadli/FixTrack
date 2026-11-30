using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FixTrack.Application.Security;

// Counts failed sign-ins across all accounts in a sliding window. Reaching the threshold sends one alert;
// the next alert can only come after another full window, so an ongoing attack does not flood the channel.
public sealed class FailedSignInMonitor(
    TimeProvider timeProvider,
    ISecurityAlertNotifier notifier,
    IOptions<FailedSignInOptions> options,
    ILogger<FailedSignInMonitor> logger)
{
    private readonly Queue<DateTimeOffset> _failures = new();
    private readonly Lock _lock = new();
    private DateTimeOffset _quietUntil = DateTimeOffset.MinValue;

    private int Threshold => Math.Max(1, options.Value.Threshold);

    private TimeSpan Window => TimeSpan.FromMinutes(Math.Max(1, options.Value.WindowMinutes));

    public int FailuresInWindow
    {
        get
        {
            lock (_lock)
            {
                DropExpired(timeProvider.GetUtcNow());
                return _failures.Count;
            }
        }
    }

    public async Task RecordFailureAsync(string? remoteAddress)
    {
        SecurityAlert? alert = null;
        int count;

        lock (_lock)
        {
            var now = timeProvider.GetUtcNow();
            DropExpired(now);
            _failures.Enqueue(now);
            count = _failures.Count;

            if (count >= Threshold && now >= _quietUntil)
            {
                _quietUntil = now + Window;
                alert = new SecurityAlert(
                    "Repeated failed sign-ins",
                    $"{count} failed sign-ins in the last {Window.TotalMinutes:0} minutes.",
                    now);
            }
        }

        logger.LogWarning("Failed sign-in from {RemoteAddress} ({Count} in the current window).", remoteAddress ?? "unknown", count);

        if (alert is null)
        {
            return;
        }

        try
        {
            // Not tied to the request: the alert should go out even if the client disconnects.
            await notifier.NotifyAsync(alert, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not send the security alert.");
        }
    }

    private void DropExpired(DateTimeOffset now)
    {
        while (_failures.TryPeek(out var failedAt) && failedAt <= now - Window)
        {
            _failures.Dequeue();
        }
    }
}
