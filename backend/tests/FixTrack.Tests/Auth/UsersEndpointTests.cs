using System.Net;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Auth;

[Collection(PostgresCollection.Name)]
public sealed class UsersEndpointTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("frontdesk@fixtrack.local")]
    [InlineData("manager@fixtrack.local")]
    public async Task Technicians_AreListedForFrontDeskAndManager(string email)
    {
        await using var factory = postgres.CreateFactory();
        using var client = await factory.CreateSignedInClientAsync(email);

        using var response = await client.GetAsync("/api/v1/users?role=Technician");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        var users = body.RootElement.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(["Elvin Guliyev", "Tural Mammadli"], users.Select(user => user.GetProperty("name").GetString()));
        Assert.All(users, user => Assert.Equal("Technician", user.GetProperty("role").GetString()));
    }

    [Fact]
    public async Task AllUsers_AreListedWithoutRoleFilter()
    {
        await using var factory = postgres.CreateFactory();
        using var client = await factory.CreateSignedInClientAsync("manager@fixtrack.local");

        using var response = await client.GetAsync("/api/v1/users");

        using var body = await response.ReadJsonAsync();
        Assert.Equal(4, body.RootElement.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task Technician_Gets403Envelope()
    {
        await using var factory = postgres.CreateFactory();
        using var client = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");

        using var response = await client.GetAsync("/api/v1/users?role=Technician");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await response.ReadErrorAsync("FORBIDDEN");
    }

    [Fact]
    public async Task AnonymousRequest_Gets401()
    {
        await using var factory = new FixTrackApiFactory();

        using var response = await factory.CreateClient().GetAsync("/api/v1/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await response.ReadErrorAsync("UNAUTHORIZED");
    }

    [Theory]
    [InlineData("technician")]
    [InlineData("Admin")]
    [InlineData("1")]
    public async Task UnknownRole_Returns400(string role)
    {
        await using var factory = postgres.CreateFactory();
        using var client = await factory.CreateSignedInClientAsync("manager@fixtrack.local");

        using var response = await client.GetAsync($"/api/v1/users?role={role}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.ReadErrorAsync("VALIDATION_ERROR");
        Assert.Equal("role must be one of: FrontDesk, Technician, Manager.",
            error.GetProperty("details")[0].GetProperty("message").GetString());
    }
}
