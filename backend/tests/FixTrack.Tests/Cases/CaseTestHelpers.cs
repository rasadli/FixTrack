using System.Net;
using System.Text.Json;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Cases;

public static class CaseTestHelpers
{
    public static async Task<string> CaseIdAsync(this HttpClient client, string trackingCode)
    {
        using var response = await client.GetAsync($"/api/v1/cases?trackingCode={trackingCode}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").EnumerateArray().Single().GetProperty("id").GetString()!;
    }

    public static async Task<JsonElement> DataAsync(this HttpResponseMessage response)
    {
        using var body = await response.ReadJsonAsync();
        Assert.True(body.RootElement.GetProperty("success").GetBoolean());
        return body.RootElement.GetProperty("data").Clone();
    }

    public static async Task<List<string>> FieldErrorsAsync(this HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.ReadErrorAsync("VALIDATION_ERROR");
        return error.GetProperty("details").EnumerateArray().Select(d => d.GetProperty("field").GetString()!).ToList();
    }

    public static List<string> Codes(this JsonElement items) =>
        items.EnumerateArray().Select(item => item.GetProperty("trackingCode").GetString()!).ToList();

    public static object NewCaseBody(
        string caseType = "Repair",
        string name = "Rauf Aliyev",
        string phone = "+994 (50) 111-22-33",
        string? email = "Rauf@Example.com",
        string deviceCategory = "Laptop",
        string device = "Dell XPS 13",
        string issue = "Keyboard keys stop working after an update.",
        string? technicianId = null) => new
    {
        caseType,
        customer = new { name, phone, email },
        deviceCategory,
        device,
        issueDescription = issue,
        assignedTechnicianId = technicianId
    };
}
