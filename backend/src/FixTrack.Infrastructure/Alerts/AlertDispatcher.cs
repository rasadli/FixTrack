using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FixTrack.Infrastructure.Alerts;

// Sends queued alerts to Telegram one by one, retrying a few times. Without Telegram settings it only drains the queue.
public sealed class AlertDispatcher(
    AlertQueue queue,
    IServiceProvider services,
    TelegramOptions options,
    ILogger<AlertDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.IsConfigured)
        {
            logger.LogInformation("Telegram alerts are off (TELEGRAM_BOT_TOKEN or TELEGRAM_CHAT_ID not set); alerts are only logged.");
        }

        await foreach (var alert in queue.Reader.ReadAllAsync(stoppingToken))
        {
            if (options.IsConfigured)
            {
                await SendAsync(alert.Text, stoppingToken);
            }
        }
    }

    private async Task SendAsync(string text, CancellationToken stoppingToken)
    {
        var telegram = services.GetRequiredService<TelegramClient>();
        var attempts = Math.Max(1, options.Attempts);

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            var result = await telegram.SendAsync(text, stoppingToken);
            if (result.Success)
            {
                logger.LogInformation("Alert sent to Telegram.");
                return;
            }

            logger.LogWarning("Could not send the alert to Telegram ({Problem}), attempt {Attempt} of {Attempts}.",
                result.Problem, attempt, attempts);
            if (attempt < attempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, options.RetryDelaySeconds) * attempt), stoppingToken);
            }
        }
    }
}
