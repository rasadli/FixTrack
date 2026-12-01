using System.Net;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Auth;

public sealed class SigningKeyStartupTests
{
    [Theory]
    [InlineData("")]
    [InlineData("too-short-key")]
    public void Production_RefusesToStart_WithoutAStrongSigningKey(string key)
    {
        using var factory = new FixTrackApiFactory { EnvironmentName = "Production", JwtSigningKey = key };

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("JWT signing key", Flatten(exception));
    }

    [Fact]
    public void Production_AcceptsTheKeyFromJwtSigningKeyVariable()
    {
        using var factory = new FixTrackApiFactory
        {
            EnvironmentName = "Production",
            JwtSigningKey = "",
            Settings = { ["JWT_SIGNING_KEY"] = FixTrackApiFactory.TestSigningKey }
        };

        using var client = factory.CreateClient();
    }

    [Fact]
    public async Task Development_StartsWithARandomKey_WhenNoneIsConfigured()
    {
        await using var factory = new FixTrackApiFactory { JwtSigningKey = "" };

        using var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static string Flatten(Exception exception) =>
        exception.InnerException is null ? exception.Message : exception.Message + " " + Flatten(exception.InnerException);
}
