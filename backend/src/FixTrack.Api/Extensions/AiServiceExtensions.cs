using FixTrack.Application.Ai;
using FixTrack.Infrastructure.Ai;

namespace FixTrack.Api.Extensions;

public static class AiServiceExtensions
{
    // AiService:BaseUrl (AiService__BaseUrl, e.g. http://ai-service:8000 in Docker) and AiService:TimeoutSeconds.
    public static IServiceCollection AddFixTrackAiService(this IServiceCollection services)
    {
        services.AddHttpClient<IAiPredictionClient, AiPredictionClient>((provider, client) =>
        {
            var settings = provider.GetRequiredService<IConfiguration>().GetSection("AiService");
            var baseUrl = settings["BaseUrl"] is { Length: > 0 } configured ? configured : "http://localhost:8000";
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(settings.GetValue("TimeoutSeconds", 5), 1, 60));
        });

        return services;
    }
}
