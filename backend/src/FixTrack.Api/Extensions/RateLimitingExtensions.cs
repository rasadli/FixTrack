using System.Threading.RateLimiting;
using FixTrack.Application.Common;

namespace FixTrack.Api.Extensions;

public static class RateLimitingExtensions
{
    public const string PublicTrackingPolicy = "public-tracking";

    // Tracking codes are short, so limit anonymous lookups per client address to make guessing codes impractical.
    public static IServiceCollection AddFixTrackRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(PublicTrackingPolicy, context =>
            {
                var settings = context.RequestServices.GetRequiredService<IConfiguration>().GetSection("RateLimiting:PublicTracking");
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.GetValue("PermitLimit", 30),
                        Window = TimeSpan.FromSeconds(settings.GetValue("WindowSeconds", 60)),
                        QueueLimit = 0
                    });
            });

            options.OnRejected = (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                return new ValueTask(context.HttpContext.Response.WriteApiErrorAsync(
                    StatusCodes.Status429TooManyRequests,
                    ApiErrors.TooManyRequests("Too many tracking requests. Try again in a minute.")));
            };
        });

        return services;
    }
}
