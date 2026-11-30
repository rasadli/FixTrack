using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace FixTrack.Api.Auth;

// Read from the "Jwt" section. The signing key comes from Jwt:SigningKey or JWT_SIGNING_KEY (the name used in .env).
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32; // HS256 needs a 256-bit key

    private JwtSettings(string issuer, string audience, TimeSpan lifetime, SymmetricSecurityKey signingKey)
    {
        Issuer = issuer;
        Audience = audience;
        Lifetime = lifetime;
        SigningKey = signingKey;
    }

    public string Issuer { get; }

    public string Audience { get; }

    public TimeSpan Lifetime { get; }

    public SymmetricSecurityKey SigningKey { get; }

    public static JwtSettings Create(IConfiguration configuration, IHostEnvironment environment, ILogger logger)
    {
        var section = configuration.GetSection(SectionName);
        var key = FirstNonEmpty(section["SigningKey"], configuration["JWT_SIGNING_KEY"]);

        if (key is null)
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "JWT signing key is not configured. Set JWT_SIGNING_KEY (or Jwt__SigningKey) to a random value of at least 32 characters.");
            }

            // Development convenience: no secret in the repository; tokens stop working when the API restarts.
            key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            logger.LogWarning("JWT signing key is not configured; using a random development key. Sign in again after restarting the API.");
        }

        var keyBytes = Encoding.UTF8.GetBytes(key);
        if (keyBytes.Length < MinimumKeyBytes)
        {
            throw new InvalidOperationException($"JWT signing key must be at least {MinimumKeyBytes} bytes long.");
        }

        var minutes = section.GetValue("LifetimeMinutes", 480);
        if (minutes <= 0)
        {
            throw new InvalidOperationException("Jwt:LifetimeMinutes must be positive.");
        }

        return new JwtSettings(
            FirstNonEmpty(section["Issuer"]) ?? "FixTrack",
            FirstNonEmpty(section["Audience"]) ?? "FixTrack",
            TimeSpan.FromMinutes(minutes),
            new SymmetricSecurityKey(keyBytes));
    }

    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = SigningKey,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = FixTrackClaims.Name,
        RoleClaimType = FixTrackClaims.Role
    };

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
}
