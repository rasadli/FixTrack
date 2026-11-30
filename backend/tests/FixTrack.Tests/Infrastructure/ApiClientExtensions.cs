using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FixTrack.Tests.Infrastructure;

public static class ApiClientExtensions
{
    public const string DemoPassword = "FixTrack123!";

    public static async Task<string> LoginAsync(this HttpClient client, string email, string password = DemoPassword)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await response.ReadJsonAsync();
        return body.RootElement.GetProperty("data").GetProperty("token").GetString()!;
    }

    public static async Task<HttpClient> CreateSignedInClientAsync(this FixTrackApiFactory factory, string email)
    {
        var client = factory.CreateClient();
        client.UseToken(await client.LoginAsync(email));
        return client;
    }

    public static void UseToken(this HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    public static async Task<JsonDocument> ReadJsonAsync(this HttpResponseMessage response)
    {
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    public static async Task<JsonElement> ReadErrorAsync(this HttpResponseMessage response, string expectedCode)
    {
        using var body = await response.ReadJsonAsync();
        Assert.False(body.RootElement.GetProperty("success").GetBoolean());
        var error = body.RootElement.GetProperty("error").Clone();
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());
        return error;
    }
}
