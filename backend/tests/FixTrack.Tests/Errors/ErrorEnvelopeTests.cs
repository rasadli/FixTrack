using System.Net;
using System.Text.Json;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Errors;

public sealed class ErrorEnvelopeTests(FixTrackApiFactory factory) : IClassFixture<FixTrackApiFactory>
{
    [Fact]
    public async Task UnknownRoute_ReturnsNotFoundEnvelope()
    {
        using var response = await factory.CreateClient().GetAsync("/api/v1/does-not-exist");

        await AssertError(response, HttpStatusCode.NotFound, "NOT_FOUND", "The requested resource does not exist.");
    }

    [Fact]
    public async Task WrongMethod_ReturnsMethodNotAllowedEnvelope()
    {
        using var response = await factory.CreateClient().PostAsync("/health", content: null);

        await AssertError(response, HttpStatusCode.MethodNotAllowed, "METHOD_NOT_ALLOWED", "The HTTP method is not allowed for this resource.");
    }

    private static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string code, string message)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal(code, root.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(message, root.GetProperty("error").GetProperty("message").GetString());
    }
}
