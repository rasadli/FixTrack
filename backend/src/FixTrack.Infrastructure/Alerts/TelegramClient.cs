using System.Net.Http.Json;

namespace FixTrack.Infrastructure.Alerts;

public sealed class TelegramOptions
{
    public string? BotToken { get; set; }

    public string? ChatId { get; set; }

    public string BaseUrl { get; set; } = "https://api.telegram.org/";

    public int Attempts { get; set; } = 3;

    public int RetryDelaySeconds { get; set; } = 2;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BotToken) && !string.IsNullOrWhiteSpace(ChatId);
}

public sealed class TelegramClient(HttpClient http, TelegramOptions options)
{
    public async Task<TelegramResult> SendAsync(string text, CancellationToken cancellationToken)
    {
        try
        {
            // "./" keeps the path relative: a token always contains ':', and "bot123:ABC/…" alone parses as a URI scheme.
            using var response = await http.PostAsJsonAsync(
                $"./bot{options.BotToken!.Trim()}/sendMessage",
                new { chat_id = options.ChatId!.Trim(), text, disable_web_page_preview = true },
                cancellationToken);

            return response.IsSuccessStatusCode
                ? TelegramResult.Sent
                : new TelegramResult(false, $"Telegram answered {(int)response.StatusCode}");
        }
        catch (Exception exception) when (exception is HttpRequestException
                                              || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new TelegramResult(false, exception is TaskCanceledException ? "Telegram timed out" : "Telegram is unreachable");
        }
    }
}

public sealed record TelegramResult(bool Success, string? Problem)
{
    public static readonly TelegramResult Sent = new(true, null);
}
