using System.Net;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Cases;

// Read-only tests share one seeded database.
[Collection(PostgresCollection.Name)]
public sealed class CaseQueryTests(PostgresFixture postgres) : IAsyncLifetime
{
    private FixTrackApiFactory _factory = null!;
    private HttpClient _frontDesk = null!;

    public async Task InitializeAsync()
    {
        _factory = postgres.CreateFactory();
        _frontDesk = await _factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
    }

    public async Task DisposeAsync()
    {
        _frontDesk.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task List_ReturnsAllCases_NewestFirst_WithPageMeta()
    {
        using var response = await _frontDesk.GetAsync("/api/v1/cases");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        Assert.Equal(["FT-7Q2M", "FT-84A2", "FT-9W4C", "FT-3K9D", "FT-6R3N", "FT-2H6P", "FT-5T8X"],
            body.RootElement.GetProperty("data").Codes());
        var meta = body.RootElement.GetProperty("meta");
        Assert.Equal(7, meta.GetProperty("total").GetInt32());
        Assert.Equal(1, meta.GetProperty("page").GetInt32());
        Assert.Equal(10, meta.GetProperty("perPage").GetInt32());
        Assert.Equal(1, meta.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task List_ShowsOverdueAndNeedsReviewFlags()
    {
        var items = await (await _frontDesk.GetAsync("/api/v1/cases")).DataAsync();

        var overdue = items.EnumerateArray().Where(i => i.GetProperty("isOverdue").GetBoolean()).ToList();
        var needsReview = items.EnumerateArray().Where(i => i.GetProperty("needsReview").GetBoolean()).ToList();
        Assert.Equal("FT-2H6P", Assert.Single(overdue).GetProperty("trackingCode").GetString());
        Assert.Equal("FT-9W4C", Assert.Single(needsReview).GetProperty("trackingCode").GetString());

        var unassigned = items.EnumerateArray().Single(i => i.GetProperty("trackingCode").GetString() == "FT-7Q2M");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, unassigned.GetProperty("assignedTechnician").ValueKind);
    }

    [Theory]
    [InlineData("status=Diagnosing", new[] { "FT-84A2" })]
    [InlineData("status=AwaitingParts", new[] { "FT-9W4C", "FT-6R3N" })]
    [InlineData("q=aylin", new[] { "FT-84A2" })]
    [InlineData("q=THINKPAD", new[] { "FT-84A2" })]
    [InlineData("q=kamran@example", new[] { "FT-9W4C" })]
    [InlineData("q=050 123 45 67", new[] { "FT-84A2" })]
    [InlineData("q=%25", new string[0])]
    [InlineData("q=_", new string[0])]
    [InlineData("trackingCode=ft-9w4c", new[] { "FT-9W4C" })]
    [InlineData("status=Received&q=sony", new[] { "FT-7Q2M" })]
    public async Task List_Filters(string query, string[] expected)
    {
        var items = await (await _frontDesk.GetAsync($"/api/v1/cases?{query}")).DataAsync();

        Assert.Equal(expected, items.Codes());
    }

    [Fact]
    public async Task List_AssignedToMe_ShowsTheTechniciansCases()
    {
        using var tech1 = await _factory.CreateSignedInClientAsync("tech1@fixtrack.local");

        var items = await (await tech1.GetAsync("/api/v1/cases?assignedToMe=true")).DataAsync();

        Assert.Equal(["FT-84A2", "FT-3K9D", "FT-6R3N", "FT-2H6P"], items.Codes());
    }

    [Fact]
    public async Task List_Pages()
    {
        using var response = await _frontDesk.GetAsync("/api/v1/cases?page=3&perPage=3");

        using var body = await response.ReadJsonAsync();
        Assert.Equal(["FT-5T8X"], body.RootElement.GetProperty("data").Codes());
        Assert.Equal(3, body.RootElement.GetProperty("meta").GetProperty("totalPages").GetInt32());
    }

    [Theory]
    [InlineData("status=Done", "status")]
    [InlineData("status=diagnosing", "status")]
    [InlineData("assignedToMe=yes", "assignedToMe")]
    [InlineData("page=0", "page")]
    [InlineData("perPage=51", "perPage")]
    [InlineData("perPage=abc", "perPage")]
    public async Task List_RejectsBadQueryValues(string query, string field)
    {
        using var response = await _frontDesk.GetAsync($"/api/v1/cases?{query}");

        Assert.Equal([field], await response.FieldErrorsAsync());
    }

    [Fact]
    public async Task List_RequiresSignIn()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/v1/cases");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_ReturnsTheFullCase()
    {
        var id = await _frontDesk.CaseIdAsync("FT-9W4C");

        var data = await (await _frontDesk.GetAsync($"/api/v1/cases/{id}")).DataAsync();

        Assert.Equal("FT-9W4C", data.GetProperty("trackingCode").GetString());
        Assert.Equal("Kamran Rzayev", data.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal("Elvin Guliyev", data.GetProperty("assignedTechnician").GetProperty("name").GetString());
        Assert.Equal("Nigar Hasanova", data.GetProperty("createdBy").GetProperty("name").GetString());
        Assert.True(data.GetProperty("needsReview").GetBoolean());

        var assessment = data.GetProperty("assessment");
        Assert.True(assessment.GetProperty("flagged").GetBoolean());
        Assert.Equal(["COST_ABOVE_RANGE"], assessment.GetProperty("flagReasons").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(450m, assessment.GetProperty("estimatedCost").GetDecimal());
        Assert.Equal(320m, data.GetProperty("aiPrediction").GetProperty("costHigh").GetDecimal());
        Assert.Equal("AZN", data.GetProperty("aiPrediction").GetProperty("currency").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, data.GetProperty("review").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, data.GetProperty("closedAt").ValueKind);

        var history = data.GetProperty("statusHistory").EnumerateArray().ToList();
        Assert.Equal(["Received", "Diagnosing", "AwaitingParts"], history.Select(h => h.GetProperty("status").GetString()));
        Assert.Equal("Elvin Guliyev", history[1].GetProperty("changedBy").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("0191d1a5-0000-7000-8000-000000000000")]
    [InlineData("not-a-guid")]
    public async Task Get_Returns404_ForUnknownIds(string id)
    {
        using var response = await _frontDesk.GetAsync($"/api/v1/cases/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await response.ReadErrorAsync("NOT_FOUND");
    }

    [Theory]
    [InlineData("FT-9W4C", null)]    // flagged, waiting for review: cost hidden
    [InlineData("FT-6R3N", 110.0)]   // flagged, approved
    [InlineData("FT-3K9D", 20.0)]    // in range
    [InlineData("ft-7q2m", null)]    // not assessed yet
    public async Task PublicTracking_ShowsStatusWithoutPersonalData(string code, double? cost)
    {
        using var anonymous = _factory.CreateClient();

        using var response = await anonymous.GetAsync($"/api/v1/public/track/{code}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        var data = await response.DataAsync();
        Assert.Equal(code.ToUpperInvariant(), data.GetProperty("trackingCode").GetString());
        decimal? expectedCost = cost is null ? null : (decimal)cost;
        decimal? actualCost = data.TryGetProperty("estimatedCost", out var estimated) ? estimated.GetDecimal() : null;
        Assert.Equal(expectedCost, actualCost);

        foreach (var hidden in new[] { "customer", "Mammadova", "Rzayev", "+994", "example.com", "Hasanova", "Guliyev", "Mammadli", "changedBy", "note" })
        {
            Assert.DoesNotContain(hidden, json);
        }

        Assert.All(data.GetProperty("statusHistory").EnumerateArray(), entry =>
            Assert.Equal(["status", "at"], entry.EnumerateObject().Select(p => p.Name)));
    }

    [Theory]
    [InlineData("FT-0000")]
    [InlineData("anything-much-too-long-to-be-a-code")]
    public async Task PublicTracking_Returns404_ForUnknownCodes(string code)
    {
        using var response = await _factory.CreateClient().GetAsync($"/api/v1/public/track/{code}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await response.ReadErrorAsync("NOT_FOUND");
    }
}
