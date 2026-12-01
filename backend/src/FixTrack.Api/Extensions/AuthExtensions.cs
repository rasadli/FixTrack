using FixTrack.Api.Auth;
using FixTrack.Application.Common;
using FixTrack.Application.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;

namespace FixTrack.Api.Extensions;

public static class AuthExtensions
{
    private const string MissingTokenMessage = "Authentication required. Send an 'Authorization: Bearer <token>' header.";
    private const string InvalidTokenMessage = "The access token is invalid or has expired.";
    private const string ForbiddenMessage = "Your role is not allowed to perform this action.";

    private static readonly string[] DefaultCorsOrigins = ["http://localhost:5173", "http://localhost:3000"];

    public static IServiceCollection AddFixTrackAuth(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        // Settings are built when first needed, so test and Docker configuration is already loaded.
        services.AddSingleton(provider => JwtSettings.Create(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IHostEnvironment>(),
            provider.GetRequiredService<ILoggerFactory>().CreateLogger("FixTrack.Auth")));
        services.AddSingleton<JwtTokenService>();

        services.AddOptions<FailedSignInOptions>().BindConfiguration(FailedSignInOptions.SectionName);
        services.TryAddSingleton<ISecurityAlertNotifier, LoggingSecurityAlertNotifier>();
        services.AddSingleton<FailedSignInMonitor>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtSettings>((options, settings) =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = settings.ValidationParameters();
                options.Events = new JwtBearerEvents
                {
                    // Write the usual error envelope instead of an empty 401/403.
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.Headers[HeaderNames.WWWAuthenticate] = "Bearer";
                        var message = context.Request.Headers.ContainsKey(HeaderNames.Authorization)
                            ? InvalidTokenMessage
                            : MissingTokenMessage;
                        await context.Response.WriteApiErrorAsync(StatusCodes.Status401Unauthorized, ApiErrors.Unauthorized(message));
                    },
                    OnForbidden = context =>
                        context.Response.WriteApiErrorAsync(StatusCodes.Status403Forbidden, ApiErrors.Forbidden(ForbiddenMessage))
                };
            });

        services.AddAuthorization();

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() is { Length: > 0 } configured
                ? configured
                : DefaultCorsOrigins;
            options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod());
        });

        return services;
    }

    public static WebApplication UseFixTrackAuth(this WebApplication app)
    {
        // Fail at startup, not at the first sign-in, when the signing key is missing or too short.
        app.Services.GetRequiredService<JwtSettings>();

        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}
