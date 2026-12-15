using FixTrack.Application.Alerts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FixTrack.Application.Security;

/// <summary>
/// Counts failed sign-ins per account (email) and per client IP. When one account or one IP reaches
/// the threshold inside the window, a single [SECURITY] alert is queued for it, then that source stays
/// quiet for one window so an ongoing attack does not flood the team chat.
/// </summary>
public sealed class FailedSignInMonitor(
    TimeProvider timeProvider,
    IAlertNotifier notifier,
    IOptions<FailedSignInOptions> options,
    ILogger<FailedSignInMonitor> logger)
{
    public const string AlertText = "[SECURITY] Repeated failed sign-ins were detected.";

    // Upper bound on tracked sources, so random emails cannot grow memory without limit.
    private const int MaxTrackedSources = 10_000;

    private readonly Queue<DateTimeOffset> _allFailures = new();
    private readonly Dictionary<string, Source> _sources = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    private int Threshold => Math.Max(1, options.Value.Threshold);

    private TimeSpan Window => TimeSpan.FromMinutes(Math.Max(1, options.Value.WindowMinutes));

    /// <summary>All failed sign-ins inside the current window, across every account and IP.</summary>
    public int FailuresInWindow
    {
        get
        {
            lock (_lock)
            {
                DropExpired(timeProvider.GetUtcNow());
                return _allFailures.Count;
            }
        }
    }

    public void RecordFailure(string? email, string? remoteAddress)
    {
        Alert? alert = null;
        int accountCount;
        int ipCount;

        lock (_lock)
        {
            var now = timeProvider.GetUtcNow();
            DropExpired(now);
            _allFailures.Enqueue(now);

            var account = Track(SourceKey("account", email), now);
            var ip = Track(SourceKey("IP", remoteAddress), now);
            accountCount = account?.Failures.Count ?? 0;
            ipCount = ip?.Failures.Count ?? 0;

            // The account is reported first; the IP is reported when it alone crosses the threshold
            // (for example one client guessing many different accounts).
            var reached = new[] { account, ip }
                .Where(source => source is not null && source.Failures.Count >= Threshold && now >= source.QuietUntil)
                .ToList();

            if (reached.Count > 0)
            {
                foreach (var source in reached)
                {
                    source!.QuietUntil = now + Window;
                }

                var first = reached[0]!;
                alert = new Alert(AlertKind.Security,
                    $"{AlertText} Failed sign-ins for {first.Label}: {first.Failures.Count} in the last {Window.TotalMinutes:0} minutes " +
                    $"(threshold: {Threshold} in {Window.TotalMinutes:0} minutes).", now);
            }
        }

        logger.LogWarning(
            "Failed sign-in for {Email} from {RemoteAddress} ({AccountCount} for this account, {IpCount} from this IP in the current window).",
            email ?? "unknown", remoteAddress ?? "unknown", accountCount, ipCount);

        if (alert is null)
        {
            return;
        }

        try
        {
            notifier.Notify(alert);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not queue the security alert.");
        }
    }

    private static string? SourceKey(string kind, string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : $"{kind} {trimmed.ToLowerInvariant()}";
    }

    private Source? Track(string? key, DateTimeOffset now)
    {
        if (key is null)
        {
            return null;
        }

        if (!_sources.TryGetValue(key, out var source))
        {
            if (_sources.Count >= MaxTrackedSources)
            {
                return null;
            }

            source = new Source(key);
            _sources[key] = source;
        }

        source.Failures.Enqueue(now);
        return source;
    }

    private void DropExpired(DateTimeOffset now)
    {
        var cutoff = now - Window;

        while (_allFailures.TryPeek(out var failedAt) && failedAt <= cutoff)
        {
            _allFailures.Dequeue();
        }

        List<string>? idle = null;
        foreach (var (key, source) in _sources)
        {
            while (source.Failures.TryPeek(out var failedAt) && failedAt <= cutoff)
            {
                source.Failures.Dequeue();
            }

            if (source.Failures.Count == 0 && now >= source.QuietUntil)
            {
                (idle ??= []).Add(key);
            }
        }

        idle?.ForEach(key => _sources.Remove(key));
    }

    private sealed class Source(string label)
    {
        public string Label { get; } = label;

        public Queue<DateTimeOffset> Failures { get; } = new();

        public DateTimeOffset QuietUntil { get; set; } = DateTimeOffset.MinValue;
    }
}
