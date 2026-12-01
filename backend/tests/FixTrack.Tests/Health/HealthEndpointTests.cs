using System.Net;
using System.Text.Json;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Health;

[Collection(PostgresCollection.Name)]
public sealed class HealthEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Health_Returns200_EvenWithoutDatabase()
    {
        await using var factory = new FixTrackApiFactory();
        using var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", await ReadStatus(response));
    }

    [Fact]
    public async Task HealthDb_Returns200_WhenPostgresAnswers()
    {
        await using var factory = postgres.CreateFactory(seedDemoData: false);
        using var response = await factory.CreateClient().GetAsync("/health/db");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", await ReadStatus(response));
    }

    [Fact]
    public async Task HealthDb_Returns503_WhenPostgresIsUnreachable()
    {
        await using var factory = new FixTrackApiFactory();
        using var response = await factory.CreateClient().GetAsync("/health/db");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("unavailable", await ReadStatus(response));
    }

    [Fact]
    public async Task HealthDb_Returns503_WhenConnectionStringIsMissing()
    {
        await using var factory = new FixTrackApiFactory { ConnectionString = "" };
        using var response = await factory.CreateClient().GetAsync("/health/db");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("unavailable", await ReadStatus(response));
    }

    private static async Task<string?> ReadStatus(HttpResponseMessage response)
    {
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("status").GetString();
    }
}
