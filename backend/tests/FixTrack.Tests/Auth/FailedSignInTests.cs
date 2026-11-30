using System.Net;
using System.Net.Http.Json;
using FixTrack.Application.Security;
using FixTrack.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FixTrack.Tests.Auth;

public sealed class FailedSignInMonitorTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly RecordingNotifier _notifier = new();

    [Fact]
    public async Task AlertsOnce_WhenTheThresholdIsReachedInsideTheWindow()
    {
        var monitor = CreateMonitor();

        for (var i = 0; i < 9; i++)
        {
            await monitor.RecordFailureAsync("10.0.0.1");
            _time.Advance(TimeSpan.FromSeconds(20));
        }
        Assert.Empty(_notifier.Alerts);

        await monitor.RecordFailureAsync("10.0.0.1");
        await monitor.RecordFailureAsync("10.0.0.1");

        var alert = Assert.Single(_notifier.Alerts);
        Assert.Equal("10 failed sign-ins in the last 5 minutes.", alert.Message);
    }

    [Fact]
    public async Task DoesNotAlert_WhenFailuresAreSpreadOutsideTheWindow()
    {
        var monitor = CreateMonitor();

        for (var i = 0; i < 30; i++)
        {
            await monitor.RecordFailureAsync(null);
            _time.Advance(TimeSpan.FromSeconds(34)); // at most 9 failures fit in 5 minutes
        }

        Assert.Empty(_notifier.Alerts);
        Assert.InRange(monitor.FailuresInWindow, 1, 9);
    }

    [Fact]
    public async Task AlertsAgain_OnlyAfterAQuietWindow()
    {
        var monitor = CreateMonitor();

        for (var i = 0; i < 10; i++) await monitor.RecordFailureAsync(null);
        _time.Advance(TimeSpan.FromMinutes(4));
        for (var i = 0; i < 10; i++) await monitor.RecordFailureAsync(null);
        Assert.Single(_notifier.Alerts);

        _time.Advance(TimeSpan.FromMinutes(1));
        await monitor.RecordFailureAsync(null);

        Assert.Equal(2, _notifier.Alerts.Count);
    }

    [Fact]
    public async Task NotifierFailure_DoesNotBreakSignIn()
    {
        var monitor = new FailedSignInMonitor(_time, new ThrowingNotifier(),
            Options.Create(new FailedSignInOptions { Threshold = 1 }), NullLogger<FailedSignInMonitor>.Instance);

        await monitor.RecordFailureAsync(null);
    }

    private FailedSignInMonitor CreateMonitor() =>
        new(_time, _notifier, Options.Create(new FailedSignInOptions()), NullLogger<FailedSignInMonitor>.Instance);

    private sealed class ThrowingNotifier : ISecurityAlertNotifier
    {
        public Task NotifyAsync(SecurityAlert alert, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Telegram is down");
    }
}

[Collection(PostgresCollection.Name)]
public sealed class FailedSignInEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task TenWrongPasswords_SendOneSecurityAlert()
    {
        var notifier = new RecordingNotifier();
        await using var factory = new FixTrackApiFactory
        {
            ConnectionString = postgres.NewDatabaseConnectionString(),
            MigrateOnStartup = true,
            SeedDemoData = true,
            ConfigureServices = services => services.AddSingleton<ISecurityAlertNotifier>(notifier)
        };
        using var client = factory.CreateClient();

        for (var i = 0; i < 12; i++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/login",
                new { email = "manager@fixtrack.local", password = $"guess-{i}" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        Assert.Single(notifier.Alerts);
        Assert.False(string.IsNullOrEmpty(await client.LoginAsync("manager@fixtrack.local")));
    }

    [Fact]
    public async Task InvalidRequests_AreNotCountedAsFailedSignIns()
    {
        var notifier = new RecordingNotifier();
        await using var factory = new FixTrackApiFactory
        {
            ConnectionString = postgres.NewDatabaseConnectionString(),
            MigrateOnStartup = true,
            Settings = { ["Security:FailedSignIns:Threshold"] = "1" },
            ConfigureServices = services => services.AddSingleton<ISecurityAlertNotifier>(notifier)
        };

        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "manager@fixtrack.local" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(notifier.Alerts);
    }
}

public sealed class RecordingNotifier : ISecurityAlertNotifier
{
    private readonly List<SecurityAlert> _alerts = [];

    public IReadOnlyList<SecurityAlert> Alerts
    {
        get { lock (_alerts) return [.. _alerts]; }
    }

    public Task NotifyAsync(SecurityAlert alert, CancellationToken cancellationToken)
    {
        lock (_alerts) _alerts.Add(alert);
        return Task.CompletedTask;
    }
}

public sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
