using System.Net;
using System.Net.Http.Json;
using System.Text;
using FixTrack.Domain.Users;
using FixTrack.Infrastructure.Persistence;
using FixTrack.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FixTrack.Tests.Auth;

[Collection(PostgresCollection.Name)]
public sealed class AuthEndpointTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("frontdesk@fixtrack.local", "FrontDesk", "Nigar Hasanova")]
    [InlineData("tech1@fixtrack.local", "Technician", "Tural Mammadli")]
    [InlineData("manager@fixtrack.local", "Manager", "Sevinj Karimova")]
    public async Task Login_ReturnsTokenAndUser(string email, string role, string name)
    {
        await using var factory = postgres.CreateFactory();
        var before = DateTimeOffset.UtcNow;

        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = "FixTrack123!" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var data = body.RootElement.GetProperty("data");
        Assert.True(body.RootElement.GetProperty("success").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("token").GetString()));

        var expiresAt = data.GetProperty("expiresAt").GetDateTimeOffset();
        Assert.InRange(expiresAt, before.AddHours(8).AddSeconds(-2), DateTimeOffset.UtcNow.AddHours(8).AddSeconds(2));

        var user = data.GetProperty("user");
        Assert.Equal(email, user.GetProperty("email").GetString());
        Assert.Equal(role, user.GetProperty("role").GetString());
        Assert.Equal(name, user.GetProperty("name").GetString());
        Assert.True(Guid.TryParse(user.GetProperty("id").GetString(), out _));
        Assert.False(user.TryGetProperty("passwordHash", out _));
    }

    [Fact]
    public async Task Login_IgnoresEmailCaseAndSpaces()
    {
        await using var factory = postgres.CreateFactory();

        var token = await factory.CreateClient().LoginAsync("  Manager@FixTrack.LOCAL ");

        Assert.False(string.IsNullOrWhiteSpace(token));
    }

    [Theory]
    [InlineData("manager@fixtrack.local", "wrong-password")]
    [InlineData("manager@fixtrack.local", "fixtrack123!")]
    [InlineData("nobody@fixtrack.local", "FixTrack123!")]
    public async Task Login_Returns401_WithTheSameMessage_ForBadCredentials(string email, string password)
    {
        await using var factory = postgres.CreateFactory();

        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.ReadErrorAsync("UNAUTHORIZED");
        Assert.Equal("Invalid email or password.", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Login_Returns400_WhenFieldsAreMissing()
    {
        await using var factory = postgres.CreateFactory(seedDemoData: false);

        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = " " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.ReadErrorAsync("VALIDATION_ERROR");
        var fields = error.GetProperty("details").EnumerateArray().Select(detail => detail.GetProperty("field").GetString()).ToList();
        Assert.Equal(["email", "password"], fields);
    }

    [Fact]
    public async Task Login_Returns400_ForUnknownFields()
    {
        await using var factory = postgres.CreateFactory(seedDemoData: false);

        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new { email = "manager@fixtrack.local", password = "FixTrack123!", role = "Manager" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.ReadErrorAsync("VALIDATION_ERROR");
        Assert.Equal("role is not an allowed field.", error.GetProperty("details")[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task Me_ReturnsTheSignedInUser()
    {
        await using var factory = postgres.CreateFactory();
        using var client = await factory.CreateSignedInClientAsync("tech2@fixtrack.local");

        using var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var user = body.RootElement.GetProperty("data");
        Assert.Equal("Elvin Guliyev", user.GetProperty("name").GetString());
        Assert.Equal("Technician", user.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Me_Returns401Envelope_WithoutToken()
    {
        await using var factory = new FixTrackApiFactory();

        using var response = await factory.CreateClient().GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
        var error = await response.ReadErrorAsync("UNAUTHORIZED");
        Assert.StartsWith("Authentication required.", error.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("eyJhbGciOiJub25lIn0.eyJzdWIiOiIxIn0.")]
    public async Task Me_Returns401_ForMalformedTokens(string token)
    {
        await using var factory = new FixTrackApiFactory();
        using var client = factory.CreateClient();
        client.UseToken(token);

        using var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.ReadErrorAsync("UNAUTHORIZED");
        Assert.Equal("The access token is invalid or has expired.", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Me_Returns401_ForTokenSignedWithAnotherKey()
    {
        var connectionString = postgres.NewDatabaseConnectionString();
        await using var issuer = new FixTrackApiFactory
        {
            ConnectionString = connectionString, MigrateOnStartup = true, SeedDemoData = true,
            JwtSigningKey = "another-signing-key-that-is-long-enough-123"
        };
        var foreignToken = await issuer.CreateClient().LoginAsync("manager@fixtrack.local");

        await using var factory = new FixTrackApiFactory { ConnectionString = connectionString, MigrateOnStartup = true };
        using var client = factory.CreateClient();
        client.UseToken(foreignToken);
        using var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_Returns401_ForExpiredToken()
    {
        await using var factory = new FixTrackApiFactory();
        var issuedAt = DateTime.UtcNow.AddHours(-10);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "FixTrack",
            Audience = "FixTrack",
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = issuedAt.AddHours(8),
            Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["role"] = "Manager" },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(FixTrackApiFactory.TestSigningKey)), SecurityAlgorithms.HmacSha256)
        });
        using var client = factory.CreateClient();
        client.UseToken(token);

        using var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_Returns401_WhenTheAccountWasDeleted()
    {
        await using var factory = postgres.CreateFactory(seedDemoData: false);
        using var client = factory.CreateClient();
        var user = new User { Id = Guid.NewGuid(), Name = "Temp User", Email = "temp@fixtrack.local", Role = UserRole.FrontDesk };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, "Temp-Password-1");
            var db = scope.ServiceProvider.GetRequiredService<FixTrackDbContext>();
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        client.UseToken(await client.LoginAsync("temp@fixtrack.local", "Temp-Password-1"));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FixTrackDbContext>();
            db.Users.Remove(await db.Users.FindAsync(user.Id) ?? throw new InvalidOperationException());
            await db.SaveChangesAsync();
        }

        using var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await response.ReadErrorAsync("UNAUTHORIZED");
    }

    [Fact]
    public async Task OpenApiDocument_IsPublic_AndDescribesBearerAuth()
    {
        await using var factory = new FixTrackApiFactory();

        using var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"bearer\"", document);
        Assert.Contains("/api/v1/auth/login", document);
    }
}
