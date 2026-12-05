using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FixTrack.Application.Alerts;
using FixTrack.Infrastructure.Alerts;
using FixTrack.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FixTrack.Tests.Alerts;

public sealed class TelegramDispatchTests
{
    private const string Token = "123456:TEST-SECRET-TOKEN";

    [Fact]
    public async Task QueuedAlert_IsSentToTelegram_AsPlainText()
    {
        var telegram = new FakeTelegram(_ => HttpStatusCode.OK);
        await using var run = await DispatcherRun.StartAsync(telegram, Options());

        run.Queue.Notify(new Alert(AlertKind.Review, "[REVIEW] Case FT-84A2 has an estimate outside the AI range.", DateTimeOffset.UtcNow));

        var request = await telegram.NextRequestAsync();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal($"http://telegram.test/bot{Token}/sendMessage", request.Uri);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("42", body.RootElement.GetProperty("chat_id").GetString());
        Assert.Equal("[REVIEW] Case FT-84A2 has an estimate outside the AI range.", body.RootElement.GetProperty("text").GetString());
        Assert.False(body.RootElement.TryGetProperty("parse_mode", out _));
    }

    [Fact]
    public async Task FailedSend_IsRetried()
    {
        var attempt = 0;
        var telegram = new FakeTelegram(_ => ++attempt < 3 ? HttpStatusCode.InternalServerError : HttpStatusCode.OK);
        await using var run = await DispatcherRun.StartAsync(telegram, Options());

        run.Queue.Notify(new Alert(AlertKind.Security, "[SECURITY] Repeated failed sign-ins were detected.", DateTimeOffset.UtcNow));

        for (var i = 0; i < 3; i++) await telegram.NextRequestAsync();
        await run.WaitForLogAsync("Alert sent to Telegram.");
        Assert.Equal(3, attempt);
    }

    [Fact]
    public async Task UnreachableTelegram_GivesUp_AndNextAlertsStillGoOut()
    {
        var calls = 0;
        var telegram = new FakeTelegram(_ => ++calls <= 3 ? throw new HttpRequestException("Connection refused") : HttpStatusCode.OK);
        await using var run = await DispatcherRun.StartAsync(telegram, Options());

        run.Queue.Notify(new Alert(AlertKind.Security, "first", DateTimeOffset.UtcNow));
        run.Queue.Notify(new Alert(AlertKind.Security, "second", DateTimeOffset.UtcNow));

        for (var i = 0; i < 4; i++) await telegram.NextRequestAsync();
        await run.WaitForLogAsync("Alert sent to Telegram.");
        Assert.Contains(run.Logs, line => line.Contains("Telegram is unreachable") && line.Contains("attempt 3 of 3"));
        Assert.DoesNotContain(run.Logs, line => line.Contains(Token));
    }

    [Fact]
    public async Task WithoutTelegramSettings_AlertsAreOnlyLogged()
    {
        var telegram = new FakeTelegram(_ => HttpStatusCode.OK);
        await using var run = await DispatcherRun.StartAsync(telegram, new TelegramOptions { BaseUrl = "http://telegram.test/" });

        run.Queue.Notify(new Alert(AlertKind.Security, "[SECURITY] Repeated failed sign-ins were detected.", DateTimeOffset.UtcNow));
        await Task.Delay(300);

        Assert.Equal(0, telegram.RequestCount);
        Assert.Contains(run.Logs, line => line.Contains("[SECURITY] Repeated failed sign-ins were detected."));
        Assert.Contains(run.Logs, line => line.Contains("Telegram alerts are off"));
    }

    private static TelegramOptions Options() => new()
    {
        BotToken = Token,
        ChatId = "42",
        BaseUrl = "http://telegram.test/",
        RetryDelaySeconds = 0
    };

    private sealed class DispatcherRun : IAsyncDisposable
    {
        private readonly CapturingLoggerProvider _logs = new();
        private readonly ServiceProvider _services;
        private readonly AlertDispatcher _dispatcher;

        private DispatcherRun(FakeTelegram telegram, TelegramOptions options)
        {
            var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(_logs).SetMinimumLevel(LogLevel.Information));
            Queue = new AlertQueue(loggerFactory.CreateLogger<AlertQueue>());
            _services = new ServiceCollection()
                .AddSingleton(new TelegramClient(new HttpClient(telegram) { BaseAddress = new Uri(options.BaseUrl) }, options))
                .BuildServiceProvider();
            _dispatcher = new AlertDispatcher(Queue, _services, options, loggerFactory.CreateLogger<AlertDispatcher>());
        }

        public AlertQueue Queue { get; }

        public IReadOnlyList<string> Logs => _logs.Lines;

        public static async Task<DispatcherRun> StartAsync(FakeTelegram telegram, TelegramOptions options)
        {
            var run = new DispatcherRun(telegram, options);
            await run._dispatcher.StartAsync(CancellationToken.None);
            return run;
        }

        public async Task WaitForLogAsync(string text)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!Logs.Any(line => line.Contains(text)))
            {
                await Task.Delay(20, timeout.Token);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _dispatcher.StopAsync(CancellationToken.None);
            _dispatcher.Dispose();
            await _services.DisposeAsync();
        }
    }
}

[Collection(PostgresCollection.Name)]
public sealed class TelegramAlertEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task FailedSignIns_ReachTelegram_AndTheTokenNeverAppearsInLogs()
    {
        const string token = "987654:ENDPOINT-SECRET-TOKEN";
        var telegram = new FakeTelegram(_ => HttpStatusCode.OK);
        var logs = new CapturingLoggerProvider();
        await using var factory = new FixTrackApiFactory
        {
            ConnectionString = postgres.NewDatabaseConnectionString(),
            MigrateOnStartup = true,
            SeedDemoData = true,
            Settings =
            {
                ["TELEGRAM_BOT_TOKEN"] = token,
                ["TELEGRAM_CHAT_ID"] = "-100200300",
                ["Telegram:BaseUrl"] = "http://telegram.test/",
                ["Security:FailedSignIns:Threshold"] = "3"
            },
            ConfigureServices = services =>
            {
                services.AddSingleton<ILoggerProvider>(logs);
                services.AddHttpClient<TelegramClient>().ConfigurePrimaryHttpMessageHandler(() => telegram);
            }
        };
        using var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "manager@fixtrack.local", password = "wrong" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var request = await telegram.NextRequestAsync();
        Assert.Equal($"http://telegram.test/bot{token}/sendMessage", request.Uri);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("-100200300", body.RootElement.GetProperty("chat_id").GetString());
        Assert.StartsWith("[SECURITY] Repeated failed sign-ins were detected.", body.RootElement.GetProperty("text").GetString());

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!logs.Lines.Any(line => line.Contains("Alert sent to Telegram.")))
        {
            await Task.Delay(20, timeout.Token);
        }
        Assert.DoesNotContain(logs.Lines, line => line.Contains(token));
    }
}

public sealed record RecordedRequest(HttpMethod Method, string Uri, string Body);

// Stands in for api.telegram.org: records each request and answers with the status the test chooses.
public sealed class FakeTelegram(Func<int, HttpStatusCode> answer) : HttpMessageHandler
{
    private readonly System.Threading.Channels.Channel<RecordedRequest> _requests =
        System.Threading.Channels.Channel.CreateUnbounded<RecordedRequest>();
    private int _count;

    public int RequestCount => Volatile.Read(ref _count);

    public async Task<RecordedRequest> NextRequestAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        return await _requests.Reader.ReadAsync(timeout.Token);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var number = Interlocked.Increment(ref _count);
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        await _requests.Writer.WriteAsync(new RecordedRequest(request.Method, request.RequestUri!.ToString(), body), cancellationToken);
        return new HttpResponseMessage(answer(number)) { Content = new StringContent("{\"ok\":true}") };
    }
}

public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IReadOnlyList<string> Lines => [.. _lines];

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, _lines);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(string category, ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            lines.Enqueue($"{logLevel} {category}: {formatter(state, exception)} {exception}");
    }
}
