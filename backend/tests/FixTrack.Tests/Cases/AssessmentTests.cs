using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FixTrack.Application.Alerts;
using FixTrack.Domain.Cases;
using FixTrack.Infrastructure.Cases;
using FixTrack.Tests.Auth;
using FixTrack.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace FixTrack.Tests.Cases;

[Collection(PostgresCollection.Name)]
public sealed class AssessmentTests(PostgresFixture postgres)
{
    private readonly FakeAiPredictionClient _ai = new();
    private readonly RecordingNotifier _alerts = new();

    private FixTrackApiFactory Factory(bool fakeAi = true) => new()
    {
        ConnectionString = postgres.NewDatabaseConnectionString(),
        MigrateOnStartup = true,
        SeedDemoData = true,
        ConfigureServices = services =>
        {
            if (fakeAi) _ai.Register(services);
            services.AddSingleton<IAlertNotifier>(_alerts);
        }
    };

    private static object Body(decimal cost = 150, int days = 3, string? explanation = null, string? completionDate = null) => new
    {
        diagnosis = "Water damage on the keyboard and power circuit.",
        repairNotes = "Clean the board, replace the keyboard.",
        partsNeeded = new[] { "keyboard", " power-ic ", "Keyboard" },
        partsAvailable = false,
        estimatedCost = cost,
        estimatedDays = days,
        estimatedCompletionDate = completionDate,
        explanation
    };

    [Fact]
    public async Task InRangeEstimate_IsSavedWithThePrediction()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var response = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", Body());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        Assert.Equal("Assessment saved. The estimate is within the AI range.", body.RootElement.GetProperty("message").GetString());
        var data = body.RootElement.GetProperty("data");
        var assessment = data.GetProperty("assessment");
        Assert.False(assessment.GetProperty("flagged").GetBoolean());
        Assert.Empty(assessment.GetProperty("flagReasons").EnumerateArray());
        Assert.Equal(["keyboard", "power-ic"], assessment.GetProperty("partsNeeded").EnumerateArray().Select(p => p.GetString()));
        Assert.Equal("Tural Mammadli", assessment.GetProperty("assessedBy").GetProperty("name").GetString());
        Assert.Equal(170m, data.GetProperty("aiPrediction").GetProperty("costHigh").GetDecimal());
        Assert.Equal("gbr-q-1", data.GetProperty("aiPrediction").GetProperty("modelVersion").GetString());
        Assert.False(data.GetProperty("needsReview").GetBoolean());
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3).ToString("yyyy-MM-dd"),
            data.GetProperty("estimatedCompletionDate").GetString());

        var sent = Assert.Single(_ai.Requests);
        Assert.Equal(CaseType.Repair, sent.CaseType);
        Assert.Equal(DeviceCategory.Laptop, sent.DeviceCategory);
        Assert.Equal("Water damage on the keyboard and power circuit.", sent.Diagnosis);
        Assert.False(sent.PartsAvailable);
        Assert.Equal(4, sent.TechnicianOpenCases); // FT-84A2, FT-3K9D, FT-2H6P, FT-6R3N
    }

    [Fact]
    public async Task OutOfRangeEstimate_WithoutExplanation_IsRejected_AndNothingIsSaved()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var response = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", Body(cost: 250, explanation: "too short"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.ReadErrorAsync("VALIDATION_ERROR");
        var detail = error.GetProperty("details").EnumerateArray().Single();
        Assert.Equal("explanation", detail.GetProperty("field").GetString());
        Assert.Contains("COST_ABOVE_RANGE", detail.GetProperty("message").GetString());
        Assert.Contains("80–170 AZN", detail.GetProperty("message").GetString());

        var current = await (await technician.GetAsync($"/api/v1/cases/{id}")).DataAsync();
        Assert.Equal(JsonValueKind.Null, current.GetProperty("assessment").ValueKind);
        Assert.Equal(JsonValueKind.Null, current.GetProperty("aiPrediction").ValueKind);
    }

    [Fact]
    public async Task OutOfRangeEstimate_WithExplanation_IsFlaggedForReview()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var response = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment",
            Body(cost: 60, days: 9, explanation: "Customer brings their own keyboard, but the board needs a slow repair."));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        Assert.Equal("Assessment saved. The estimate is outside the AI range and needs manager review.",
            body.RootElement.GetProperty("message").GetString());
        var data = body.RootElement.GetProperty("data");
        Assert.True(data.GetProperty("assessment").GetProperty("flagged").GetBoolean());
        Assert.Equal(["COST_BELOW_RANGE", "DAYS_ABOVE_RANGE"],
            data.GetProperty("assessment").GetProperty("flagReasons").EnumerateArray().Select(r => r.GetString()));
        Assert.True(data.GetProperty("needsReview").GetBoolean());
    }

    [Fact]
    public async Task AiServiceDown_SavesWithoutPrediction_AndDoesNotFlag()
    {
        await using var factory = Factory(fakeAi: false); // real client, pointed at a closed port
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var response = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", Body(cost: 5000));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        Assert.Equal("Assessment saved, but the AI estimate is unavailable.", body.RootElement.GetProperty("message").GetString());
        var data = body.RootElement.GetProperty("data");
        Assert.Equal(JsonValueKind.Null, data.GetProperty("aiPrediction").ValueKind);
        Assert.False(data.GetProperty("assessment").GetProperty("flagged").GetBoolean());
        Assert.Equal(5000m, data.GetProperty("assessment").GetProperty("estimatedCost").GetDecimal());
    }

    [Fact]
    public async Task Reassessment_ReplacesTheEstimate_AndClearsTheOldReview()
    {
        await using var factory = Factory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        var id = await manager.CaseIdAsync("FT-6R3N"); // flagged and approved in the seed

        using var response = await manager.PutAsJsonAsync($"/api/v1/cases/{id}/assessment",
            Body(cost: 100, days: 4, completionDate: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10).ToString("yyyy-MM-dd")));

        var data = await response.DataAsync();
        Assert.Equal(JsonValueKind.Null, data.GetProperty("review").ValueKind);
        Assert.False(data.GetProperty("assessment").GetProperty("flagged").GetBoolean());
        Assert.Equal("Sevinj Karimova", data.GetProperty("assessment").GetProperty("assessedBy").GetProperty("name").GetString());
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10).ToString("yyyy-MM-dd"),
            data.GetProperty("estimatedCompletionDate").GetString());
    }

    [Fact]
    public async Task Assessment_ReportsMissingFields()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var response = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", new { });

        Assert.Equal(["diagnosis", "partsAvailable", "estimatedCost", "estimatedDays"], await response.FieldErrorsAsync());
        Assert.Empty(_ai.Requests);
    }

    [Theory]
    [InlineData("{\"estimatedCost\":-1}", "estimatedCost")]
    [InlineData("{\"estimatedCost\":10.555}", "estimatedCost")]
    [InlineData("{\"estimatedDays\":400}", "estimatedDays")]
    [InlineData("{\"estimatedCompletionDate\":\"2020-01-01\"}", "estimatedCompletionDate")]
    [InlineData("{\"partsNeeded\":[\"\"]}", "partsNeeded")]
    public async Task Assessment_ValidatesValues(string overrideJson, string field)
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");
        var body = JsonSerializer.SerializeToNode(Body())!.AsObject();
        foreach (var (key, value) in JsonNodeObject(overrideJson))
        {
            body[key] = value?.DeepClone();
        }

        using var response = await technician.PutAsync($"/api/v1/cases/{id}/assessment",
            new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal([field], await response.FieldErrorsAsync());
    }

    [Fact]
    public async Task Assessment_RespectsRolesAndCaseState()
    {
        await using var factory = Factory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        using var technician = await factory.CreateSignedInClientAsync("tech2@fixtrack.local");
        var openId = await frontDesk.CaseIdAsync("FT-84A2");
        var closedId = await frontDesk.CaseIdAsync("FT-5T8X");

        using var forbidden = await frontDesk.PutAsJsonAsync($"/api/v1/cases/{openId}/assessment", Body());
        using var closed = await technician.PutAsJsonAsync($"/api/v1/cases/{closedId}/assessment", Body());
        using var missing = await technician.PutAsJsonAsync($"/api/v1/cases/{Guid.NewGuid()}/assessment", Body());

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Review_Approval_ClearsNeedsReview_AndShowsTheCostPublicly()
    {
        await using var factory = Factory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        var id = await manager.CaseIdAsync("FT-9W4C");

        using var response = await manager.PostAsJsonAsync($"/api/v1/cases/{id}/review",
            new { decision = "Approved", note = "Original board only; confirmed with the customer." });
        using var again = await manager.PostAsJsonAsync($"/api/v1/cases/{id}/review",
            new { decision = "Rejected", note = "Changed my mind." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        Assert.Equal("Estimate approved.", body.RootElement.GetProperty("message").GetString());
        var data = body.RootElement.GetProperty("data");
        var review = data.GetProperty("review");
        Assert.Equal("Approved", review.GetProperty("decision").GetString());
        Assert.Equal("Sevinj Karimova", review.GetProperty("reviewedBy").GetProperty("name").GetString());
        Assert.False(data.GetProperty("needsReview").GetBoolean());

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var tracked = await (await factory.CreateClient().GetAsync("/api/v1/public/track/FT-9W4C")).DataAsync();
        Assert.Equal(450m, tracked.GetProperty("estimatedCost").GetDecimal());
    }

    [Fact]
    public async Task Review_Rejection_ThenANewFlaggedAssessment_NeedsReviewAgain()
    {
        await using var factory = Factory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        using var technician = await factory.CreateSignedInClientAsync("tech2@fixtrack.local");
        var id = await manager.CaseIdAsync("FT-9W4C");

        using var rejected = await manager.PostAsJsonAsync($"/api/v1/cases/{id}/review",
            new { decision = "Rejected", note = "Try a board repair first." });
        using var body = await rejected.ReadJsonAsync();
        Assert.Equal("Estimate rejected. The technician needs to submit a new assessment.",
            body.RootElement.GetProperty("message").GetString());
        Assert.False(body.RootElement.GetProperty("data").GetProperty("needsReview").GetBoolean());

        using var reassessed = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment",
            Body(cost: 300, explanation: "Board repair needs a replacement power controller chip."));
        var data = await reassessed.DataAsync();
        Assert.True(data.GetProperty("needsReview").GetBoolean());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("review").ValueKind);
    }

    [Theory]
    [InlineData("FT-84A2", "manager@fixtrack.local", "{\"decision\":\"Approved\",\"note\":\"Looks fine.\"}", HttpStatusCode.Conflict)]
    [InlineData("FT-9W4C", "tech2@fixtrack.local", "{\"decision\":\"Approved\",\"note\":\"Looks fine.\"}", HttpStatusCode.Forbidden)]
    [InlineData("FT-9W4C", "frontdesk@fixtrack.local", "{\"decision\":\"Approved\",\"note\":\"Looks fine.\"}", HttpStatusCode.Forbidden)]
    [InlineData("FT-9W4C", "manager@fixtrack.local", "{}", HttpStatusCode.BadRequest)]
    [InlineData("FT-9W4C", "manager@fixtrack.local", "{\"decision\":\"Maybe\",\"note\":\"Looks fine.\"}", HttpStatusCode.BadRequest)]
    [InlineData("FT-9W4C", "manager@fixtrack.local", "{\"decision\":\"Approved\",\"note\":\"ok\"}", HttpStatusCode.BadRequest)]
    public async Task Review_RejectsInvalidRequests(string code, string email, string json, HttpStatusCode expected)
    {
        await using var factory = Factory();
        using var client = await factory.CreateSignedInClientAsync(email);
        var id = await client.CaseIdAsync(code);

        using var response = await client.PostAsync($"/api/v1/cases/{id}/review",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task FlaggedEstimate_SendsOneReviewAlert_WithTheTrackingCode()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var inRange = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", Body());
        Assert.Empty(_alerts.Alerts);

        using var missingExplanation = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", Body(cost: 60, days: 9));
        Assert.Equal(HttpStatusCode.BadRequest, missingExplanation.StatusCode);
        Assert.Empty(_alerts.Alerts);

        using var flagged = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment",
            Body(cost: 60, days: 9, explanation: "Customer brings their own keyboard, but the board needs a slow repair."));
        Assert.Equal(HttpStatusCode.OK, flagged.StatusCode);

        var alert = Assert.Single(_alerts.Alerts);
        Assert.Equal(AlertKind.Review, alert.Kind);
        Assert.Equal("[REVIEW] Case FT-84A2 has an estimate outside the AI range and requires manager review. " +
                     "Estimate: 60.00 AZN, 9 days; AI range: 80.00–170.00 AZN, 2–6 days. " +
                     "Reasons: COST_BELOW_RANGE, DAYS_ABOVE_RANGE.", alert.Text);
    }

    [Fact]
    public async Task AiServiceDown_SendsAiFallbackAlert_AndNoReviewAlert()
    {
        await using var factory = Factory(fakeAi: false);
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var response = await technician.PutAsJsonAsync($"/api/v1/cases/{id}/assessment", Body(cost: 5000));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var alert = Assert.Single(_alerts.Alerts);
        Assert.Equal(AlertKind.Ai, alert.Kind);
        Assert.Equal("[AI] Case FT-84A2 was assessed without an AI range because the AI service gave no valid answer. " +
                     "AI fallbacks: 1 (threshold: every fallback is reported).", alert.Text);
    }

    private static System.Text.Json.Nodes.JsonObject JsonNodeObject(string json) =>
        System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
}
