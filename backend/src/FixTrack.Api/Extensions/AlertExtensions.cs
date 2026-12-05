using FixTrack.Application.Alerts;
using FixTrack.Infrastructure.Alerts;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FixTrack.Api.Extensions;

public static class AlertExtensions
{
    // [SECURITY] and [REVIEW] alerts: always logged, and sent to Telegram when TELEGRAM_BOT_TOKEN and TELEGRAM_CHAT_ID are set.
    public static IServiceCollection AddFixTrackAlerts(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var options = new TelegramOptions();
            configuration.GetSection("Telegram").Bind(options);
            options.BotToken = FirstNonEmpty(options.BotToken, configuration["TELEGRAM_BOT_TOKEN"]);
            options.ChatId = FirstNonEmpty(options.ChatId, configuration["TELEGRAM_CHAT_ID"]);
            return options;
        });

        services.AddSingleton<AlertQueue>();
        services.TryAddSingleton<IAlertNotifier>(provider => provider.GetRequiredService<AlertQueue>());

        services.AddHttpClient<TelegramClient>((provider, http) =>
            {
                var options = provider.GetRequiredService<TelegramOptions>();
                http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(10);
            })
            // The bot token is in the request URL; the default HttpClient logs would write it to the log.
            .RemoveAllLoggers();

        services.AddHostedService<AlertDispatcher>();
        return services;
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
}
