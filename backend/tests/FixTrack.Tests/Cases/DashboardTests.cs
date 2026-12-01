using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Cases;

[Collection(PostgresCollection.Name)]
public sealed class DashboardTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Manager_SeesCountsAndLists_ForTheSeedData()
    {
        await using var factory = postgres.CreateFactory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");

        using var response = await manager.GetAsync("/api/v1/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await response.DataAsync();
        var counts = data.GetProperty("counts");
        Assert.Equal(6, counts.GetProperty("open").GetInt32());
        Assert.Equal(1, counts.GetProperty("overdue").GetInt32());
        Assert.Equal(1, counts.GetProperty("needsReview").GetInt32());

        var byStatus = counts.GetProperty("byStatus").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        Assert.Equal(new Dictionary<string, int>
        {
            ["Received"] = 1, ["Diagnosing"] = 1, ["AwaitingParts"] = 2, ["InRepair"] = 2, ["ReadyForPickup"] = 0, ["Closed"] = 1
        }, byStatus);

        Assert.Equal(["FT-2H6P"], data.GetProperty("overdue").Codes());
        Assert.Equal(["FT-9W4C"], data.GetProperty("needsReview").Codes());
        Assert.Equal(["FT-7Q2M", "FT-84A2", "FT-9W4C", "FT-3K9D", "FT-6R3N", "FT-5T8X", "FT-2H6P"], data.GetProperty("recent").Codes());

        var overdue = data.GetProperty("overdue")[0];
        Assert.True(overdue.GetProperty("isOverdue").GetBoolean());
        Assert.Equal("Tural Mammadli", overdue.GetProperty("assignedTechnician").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("frontdesk@fixtrack.local")]
    [InlineData("tech1@fixtrack.local")]
    public async Task OtherRoles_Get403(string email)
    {
        await using var factory = postgres.CreateFactory();
        using var client = await factory.CreateSignedInClientAsync(email);

        using var response = await client.GetAsync("/api/v1/dashboard");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await response.ReadErrorAsync("FORBIDDEN");
    }

    [Fact]
    public async Task Anonymous_Gets401()
    {
        await using var factory = new FixTrackApiFactory();

        using var response = await factory.CreateClient().GetAsync("/api/v1/dashboard");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Counts_FollowChanges()
    {
        await using var factory = postgres.CreateFactory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");

        await manager.PostAsJsonAsync($"/api/v1/cases/{await manager.CaseIdAsync("FT-2H6P")}/status", new { status = "ReadyForPickup" });
        await manager.PostAsJsonAsync($"/api/v1/cases/{await manager.CaseIdAsync("FT-9W4C")}/review",
            new { decision = "Approved", note = "Original board only." });
        await manager.PostAsJsonAsync($"/api/v1/cases/{await manager.CaseIdAsync("FT-7Q2M")}/close", new { outcome = "ReturnApproved" });

        var data = await (await manager.GetAsync("/api/v1/dashboard")).DataAsync();
        var counts = data.GetProperty("counts");
        Assert.Equal(5, counts.GetProperty("open").GetInt32());
        Assert.Equal(0, counts.GetProperty("overdue").GetInt32());
        Assert.Equal(0, counts.GetProperty("needsReview").GetInt32());
        Assert.Empty(data.GetProperty("overdue").EnumerateArray());
        Assert.Empty(data.GetProperty("needsReview").EnumerateArray());
        Assert.Equal("FT-7Q2M", data.GetProperty("recent")[0].GetProperty("trackingCode").GetString());
    }

    [Fact]
    public async Task ClosedFlaggedCase_NoLongerNeedsReview()
    {
        var ai = new FakeAiPredictionClient();
        await using var factory = new FixTrackApiFactory
        {
            ConnectionString = postgres.NewDatabaseConnectionString(),
            MigrateOnStartup = true,
            SeedDemoData = true,
            ConfigureServices = ai.Register
        };
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        var id = await manager.CaseIdAsync("FT-84A2");

        using var assessed = await manager.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", new
        {
            diagnosis = "Liquid damage on the main board.",
            partsAvailable = true,
            estimatedCost = 900,
            estimatedDays = 3,
            explanation = "Customer asked for an original board from the manufacturer."
        });
        Assert.True((await assessed.DataAsync()).GetProperty("needsReview").GetBoolean());

        using var closed = await manager.PostAsJsonAsync($"/api/v1/cases/{id}/close", new { outcome = "RequestRejected" });
        var closedCase = await closed.DataAsync();
        Assert.False(closedCase.GetProperty("needsReview").GetBoolean());

        var data = await (await manager.GetAsync("/api/v1/dashboard")).DataAsync();
        Assert.Equal(["FT-9W4C"], data.GetProperty("needsReview").Codes());
        Assert.Equal(1, data.GetProperty("counts").GetProperty("needsReview").GetInt32());

        var list = await (await manager.GetAsync("/api/v1/cases?trackingCode=FT-84A2")).DataAsync();
        Assert.False(list[0].GetProperty("needsReview").GetBoolean());
    }
}
