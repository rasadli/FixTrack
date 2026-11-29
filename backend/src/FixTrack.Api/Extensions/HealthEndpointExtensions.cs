using FixTrack.Infrastructure.Persistence;

namespace FixTrack.Api.Extensions;

public static class HealthEndpointExtensions
{
    // Plain JSON for Docker healthchecks and Uptime Kuma: /health = process is up, /health/db = PostgreSQL answers.
    public static WebApplication MapHealth(this WebApplication app)
    {
        var health = app.MapGroup("/health").AllowAnonymous().WithTags("Health");

        health.MapGet("", () => Results.Ok(new HealthStatus("ok")));

        health.MapGet("/db", async (HttpContext context, CancellationToken cancellationToken) =>
            await CanConnect(context.RequestServices, cancellationToken)
                ? Results.Ok(new HealthStatus("ok"))
                : Results.Json(new HealthStatus("unavailable"), statusCode: StatusCodes.Status503ServiceUnavailable));

        return app;
    }

    // The context is resolved inside the try block so a missing connection string also reports 503, not 500.
    private static async Task<bool> CanConnect(IServiceProvider services, CancellationToken cancellationToken)
    {
        try
        {
            var db = services.GetRequiredService<FixTrackDbContext>();
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }

    public sealed record HealthStatus(string Status);
}
