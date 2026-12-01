using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Cases;

// Every test gets its own seeded database, because these tests change data.
[Collection(PostgresCollection.Name)]
public sealed class CaseCommandTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Create_StartsAReceivedCase_WithTrackingCodeAndHistory()
    {
        await using var factory = postgres.CreateFactory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        var technicianId = await TechnicianIdAsync(frontDesk, "Tural Mammadli");

        using var response = await frontDesk.PostAsJsonAsync("/api/v1/cases", CaseTestHelpers.NewCaseBody(technicianId: technicianId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var data = await response.DataAsync();
        var id = data.GetProperty("id").GetString();
        Assert.EndsWith($"/api/v1/cases/{id}", response.Headers.Location!.ToString());
        Assert.Matches(new Regex("^FT-[2-9A-HJ-NP-Z]{4}$"), data.GetProperty("trackingCode").GetString());
        Assert.Equal("Received", data.GetProperty("status").GetString());
        Assert.Equal("+994501112233", data.GetProperty("customer").GetProperty("phone").GetString());
        Assert.Equal("rauf@example.com", data.GetProperty("customer").GetProperty("email").GetString());
        Assert.Equal(technicianId, data.GetProperty("assignedTechnician").GetProperty("id").GetString());
        Assert.Equal("Nigar Hasanova", data.GetProperty("createdBy").GetProperty("name").GetString());
        Assert.False(data.GetProperty("isOverdue").GetBoolean());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("assessment").ValueKind);

        var history = Assert.Single(data.GetProperty("statusHistory").EnumerateArray());
        Assert.Equal("Received", history.GetProperty("status").GetString());
        Assert.Equal("Nigar Hasanova", history.GetProperty("changedBy").GetProperty("name").GetString());

        using var tracked = await factory.CreateClient().GetAsync($"/api/v1/public/track/{data.GetProperty("trackingCode").GetString()}");
        Assert.Equal(HttpStatusCode.OK, tracked.StatusCode);
    }

    [Fact]
    public async Task Create_IsNotAllowedForTechnicians()
    {
        await using var factory = postgres.CreateFactory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");

        using var response = await technician.PostAsJsonAsync("/api/v1/cases", CaseTestHelpers.NewCaseBody());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_ReportsEveryMissingField()
    {
        await using var factory = postgres.CreateFactory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");

        using var response = await frontDesk.PostAsJsonAsync("/api/v1/cases", new { });

        Assert.Equal(["caseType", "customer", "deviceCategory", "device", "issueDescription"], await response.FieldErrorsAsync());
    }

    [Theory]
    [InlineData("phone", "12345", "customer.phone")]
    [InlineData("phone", "+994 50 abc 22 33", "customer.phone")]
    [InlineData("phone", "99+4501112233", "customer.phone")]
    [InlineData("email", "not-an-email", "customer.email")]
    [InlineData("name", "A", "customer.name")]
    [InlineData("issue", "Broken", "issueDescription")]
    public async Task Create_ValidatesFields(string field, string value, string expectedField)
    {
        await using var factory = postgres.CreateFactory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        var body = field switch
        {
            "phone" => CaseTestHelpers.NewCaseBody(phone: value),
            "email" => CaseTestHelpers.NewCaseBody(email: value),
            "name" => CaseTestHelpers.NewCaseBody(name: value),
            _ => CaseTestHelpers.NewCaseBody(issue: value)
        };

        using var response = await frontDesk.PostAsJsonAsync("/api/v1/cases", body);

        Assert.Equal([expectedField], await response.FieldErrorsAsync());
    }

    [Fact]
    public async Task Create_RejectsUnknownEnumValues()
    {
        await using var factory = postgres.CreateFactory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");

        using var response = await frontDesk.PostAsJsonAsync("/api/v1/cases", CaseTestHelpers.NewCaseBody(deviceCategory: "Toaster"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.ReadErrorAsync("VALIDATION_ERROR");
        Assert.Equal("deviceCategory must be one of: Laptop, Smartphone, Tablet, Desktop, Headphones, Smartwatch, Other.",
            error.GetProperty("details")[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task Create_OnlyAssignsTechnicians()
    {
        await using var factory = postgres.CreateFactory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        var me = await (await manager.GetAsync("/api/v1/auth/me")).DataAsync();

        using var response = await manager.PostAsJsonAsync("/api/v1/cases",
            CaseTestHelpers.NewCaseBody(technicianId: me.GetProperty("id").GetString()));

        Assert.Equal(["assignedTechnicianId"], await response.FieldErrorsAsync());
    }

    [Fact]
    public async Task Update_ReplacesTheEditableFields()
    {
        await using var factory = postgres.CreateFactory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        var id = await manager.CaseIdAsync("FT-7Q2M");
        var technicianId = await TechnicianIdAsync(manager, "Elvin Guliyev");

        using var response = await manager.PutAsJsonAsync($"/api/v1/cases/{id}", CaseTestHelpers.NewCaseBody(
            caseType: "Warranty", name: "Leyla Aliyeva", phone: "+994703456789", email: null,
            deviceCategory: "Headphones", device: "Sony WH-1000XM5", issue: "Left earcup has no sound; covered by warranty.",
            technicianId: technicianId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await response.DataAsync();
        Assert.Equal("Warranty", data.GetProperty("caseType").GetString());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("customer").GetProperty("email").ValueKind);
        Assert.Equal("Elvin Guliyev", data.GetProperty("assignedTechnician").GetProperty("name").GetString());
        Assert.Equal("Received", data.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, data.GetProperty("updatedAt").ValueKind);
    }

    [Fact]
    public async Task Update_RefusesClosedCases_AndTechnicians()
    {
        await using var factory = postgres.CreateFactory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        using var technician = await factory.CreateSignedInClientAsync("tech2@fixtrack.local");
        var closedId = await frontDesk.CaseIdAsync("FT-5T8X");

        using var closed = await frontDesk.PutAsJsonAsync($"/api/v1/cases/{closedId}", CaseTestHelpers.NewCaseBody());
        using var forbidden = await technician.PutAsJsonAsync($"/api/v1/cases/{closedId}", CaseTestHelpers.NewCaseBody());
        using var missing = await frontDesk.PutAsJsonAsync($"/api/v1/cases/{Guid.NewGuid()}", CaseTestHelpers.NewCaseBody());

        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        await closed.ReadErrorAsync("CONFLICT");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Delete_IsManagerOnly_AndRemovesTheCase()
    {
        await using var factory = postgres.CreateFactory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        var id = await manager.CaseIdAsync("FT-6R3N");

        using var forbidden = await frontDesk.DeleteAsync($"/api/v1/cases/{id}");
        using var deleted = await manager.DeleteAsync($"/api/v1/cases/{id}");
        using var again = await manager.DeleteAsync($"/api/v1/cases/{id}");
        using var get = await manager.GetAsync($"/api/v1/cases/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        using var body = await deleted.ReadJsonAsync();
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("data").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_AppendsHistoryWithUserAndNote()
    {
        await using var factory = postgres.CreateFactory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var response = await technician.PostAsJsonAsync($"/api/v1/cases/{id}/status",
            new { status = "AwaitingParts", note = "  Ordered a new keyboard.  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await response.DataAsync();
        Assert.Equal("AwaitingParts", data.GetProperty("status").GetString());
        var last = data.GetProperty("statusHistory").EnumerateArray().Last();
        Assert.Equal("AwaitingParts", last.GetProperty("status").GetString());
        Assert.Equal("Ordered a new keyboard.", last.GetProperty("note").GetString());
        Assert.Equal("Tural Mammadli", last.GetProperty("changedBy").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("completedAt").ValueKind);
    }

    [Fact]
    public async Task ChangeStatus_ToReadyForPickup_SetsCompletedAt_AndClearsOverdue()
    {
        await using var factory = postgres.CreateFactory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-2H6P");

        using var response = await technician.PostAsJsonAsync($"/api/v1/cases/{id}/status", new { status = "ReadyForPickup" });

        var data = await response.DataAsync();
        Assert.NotEqual(JsonValueKind.Null, data.GetProperty("completedAt").ValueKind);
        Assert.False(data.GetProperty("isOverdue").GetBoolean());
    }

    [Theory]
    [InlineData("FT-84A2", "{\"status\":\"Diagnosing\"}", HttpStatusCode.BadRequest)]   // already in that status
    [InlineData("FT-84A2", "{\"status\":\"Closed\"}", HttpStatusCode.BadRequest)]       // must use /close
    [InlineData("FT-84A2", "{}", HttpStatusCode.BadRequest)]
    [InlineData("FT-84A2", "{\"status\":\"Fixed\"}", HttpStatusCode.BadRequest)]
    [InlineData("FT-5T8X", "{\"status\":\"InRepair\"}", HttpStatusCode.Conflict)]       // closed case
    public async Task ChangeStatus_RejectsInvalidChanges(string code, string json, HttpStatusCode expected)
    {
        await using var factory = postgres.CreateFactory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        var id = await manager.CaseIdAsync(code);

        using var response = await manager.PostAsync($"/api/v1/cases/{id}/status",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Close_RecordsOutcomeAndClosingTime()
    {
        await using var factory = postgres.CreateFactory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        var id = await frontDesk.CaseIdAsync("FT-3K9D");

        using var response = await frontDesk.PostAsJsonAsync($"/api/v1/cases/{id}/close", new { outcome = "Replaced" });
        using var again = await frontDesk.PostAsJsonAsync($"/api/v1/cases/{id}/close", new { outcome = "Replaced" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = await response.DataAsync();
        Assert.Equal("Closed", data.GetProperty("status").GetString());
        Assert.Equal("Replaced", data.GetProperty("outcome").GetString());
        Assert.NotEqual(JsonValueKind.Null, data.GetProperty("closedAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, data.GetProperty("completedAt").ValueKind);
        var last = data.GetProperty("statusHistory").EnumerateArray().Last();
        Assert.Equal("Closed", last.GetProperty("status").GetString());
        Assert.Equal("Nigar Hasanova", last.GetProperty("changedBy").GetProperty("name").GetString());

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Close_ValidatesOutcomeAndCompletedAt_AndRole()
    {
        await using var factory = postgres.CreateFactory();
        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await frontDesk.CaseIdAsync("FT-84A2");

        using var missing = await frontDesk.PostAsJsonAsync($"/api/v1/cases/{id}/close", new { });
        using var future = await frontDesk.PostAsJsonAsync($"/api/v1/cases/{id}/close",
            new { outcome = "Repaired", completedAt = DateTimeOffset.UtcNow.AddDays(2) });
        using var forbidden = await technician.PostAsJsonAsync($"/api/v1/cases/{id}/close", new { outcome = "Repaired" });

        Assert.Equal(["outcome"], await missing.FieldErrorsAsync());
        Assert.Equal(["completedAt"], await future.FieldErrorsAsync());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task PublicTracking_IsRateLimited()
    {
        await using var factory = new FixTrackApiFactory
        {
            ConnectionString = postgres.NewDatabaseConnectionString(),
            MigrateOnStartup = true,
            SeedDemoData = true,
            Settings = { ["RateLimiting:PublicTracking:PermitLimit"] = "3" }
        };
        using var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            using var response = await client.GetAsync("/api/v1/public/track/FT-84A2");
            statuses.Add(response.StatusCode);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                await response.ReadErrorAsync("TOO_MANY_REQUESTS");
            }
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
    }

    private static async Task<string> TechnicianIdAsync(HttpClient client, string name)
    {
        var users = await (await client.GetAsync("/api/v1/users?role=Technician")).DataAsync();
        return users.EnumerateArray().Single(u => u.GetProperty("name").GetString() == name).GetProperty("id").GetString()!;
    }
}
