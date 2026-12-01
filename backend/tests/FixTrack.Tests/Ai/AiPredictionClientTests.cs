using System.Net;
using System.Text;
using System.Text.Json;
using FixTrack.Application.Ai;
using FixTrack.Domain.Cases;
using FixTrack.Infrastructure.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace FixTrack.Tests.Ai;

public sealed class AiPredictionClientTests
{
    private static readonly AiPredictionRequest Request = new(
        CaseType.Warranty, DeviceCategory.Smartphone, "Screen flickers.", "Loose display cable.", ["display-cable"], true, 2);

    [Fact]
    public async Task SendsTheContractBody_AndReadsThePrediction()
    {
        string? sentBody = null;
        Uri? sentUri = null;
        var client = Client(async request =>
        {
            sentUri = request.RequestUri;
            Assert.NotNull(request.Content!.Headers.ContentLength); // not chunked
            Assert.Equal("application/json", request.Content.Headers.ContentType?.MediaType);
            sentBody = await request.Content!.ReadAsStringAsync();
            return Json(HttpStatusCode.OK, """
                { "success": true, "message": "Prediction created.",
                  "data": { "costLow": 80.0, "costHigh": 170.5, "daysLow": 2.0, "daysHigh": 6.0, "currency": "azn", "modelVersion": "gbr-q-1" } }
                """);
        });

        var estimate = await client.PredictAsync(Request, CancellationToken.None);

        Assert.Equal(new AiEstimate(80m, 170.5m, 2m, 6m, "AZN", "gbr-q-1"), estimate);
        Assert.Equal("http://ai.test/predict", sentUri!.ToString());
        using var body = JsonDocument.Parse(sentBody!);
        var root = body.RootElement;
        Assert.Equal("Warranty", root.GetProperty("caseType").GetString());
        Assert.Equal("Smartphone", root.GetProperty("deviceCategory").GetString());
        Assert.Equal("Screen flickers.", root.GetProperty("issueDescription").GetString());
        Assert.Equal("Loose display cable.", root.GetProperty("diagnosis").GetString());
        Assert.Equal("display-cable", root.GetProperty("partsNeeded")[0].GetString());
        Assert.True(root.GetProperty("partsAvailable").GetBoolean());
        Assert.Equal(2, root.GetProperty("technicianOpenCases").GetInt32());
    }

    public static TheoryData<string, HttpStatusCode, string> UnusableAnswers => new()
    {
        { "server error", HttpStatusCode.InternalServerError, "{}" },
        { "validation error", HttpStatusCode.BadRequest, """{ "success": false, "error": { "code": "VALIDATION_ERROR", "message": "bad" } }""" },
        { "not json", HttpStatusCode.OK, "<html>oops</html>" },
        { "success false", HttpStatusCode.OK, """{ "success": false, "data": { "costLow": 1, "costHigh": 2, "daysLow": 1, "daysHigh": 2, "currency": "AZN", "modelVersion": "x" } }""" },
        { "no data", HttpStatusCode.OK, """{ "success": true }""" },
        { "low above high", HttpStatusCode.OK, """{ "success": true, "data": { "costLow": 200, "costHigh": 100, "daysLow": 1, "daysHigh": 2, "currency": "AZN", "modelVersion": "x" } }""" },
        { "negative", HttpStatusCode.OK, """{ "success": true, "data": { "costLow": -5, "costHigh": 100, "daysLow": 1, "daysHigh": 2, "currency": "AZN", "modelVersion": "x" } }""" }
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task ReturnsNull_ForUnusableAnswers(string _, HttpStatusCode status, string json)
    {
        var client = Client(_ => Task.FromResult(Json(status, json)));

        Assert.Null(await client.PredictAsync(Request, CancellationToken.None));
    }

    [Fact]
    public async Task ReturnsNull_WhenTheServiceIsUnreachable()
    {
        var client = Client(_ => throw new HttpRequestException("Connection refused"));

        Assert.Null(await client.PredictAsync(Request, CancellationToken.None));
    }

    [Fact]
    public async Task ReturnsNull_WhenTheServiceIsTooSlow()
    {
        var client = Client(async request =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None);
            return Json(HttpStatusCode.OK, "{}");
        }, timeout: TimeSpan.FromMilliseconds(200));

        Assert.Null(await client.PredictAsync(Request, CancellationToken.None));
    }

    [Fact]
    public async Task StillThrows_WhenTheCallerCancels()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var client = Client(_ => Task.FromResult(Json(HttpStatusCode.OK, "{}")));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.PredictAsync(Request, cancelled.Token));
    }

    private static AiPredictionClient Client(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler, TimeSpan? timeout = null) =>
        new(new HttpClient(new StubHandler(handler))
        {
            BaseAddress = new Uri("http://ai.test/"),
            Timeout = timeout ?? TimeSpan.FromSeconds(5)
        }, NullLogger<AiPredictionClient>.Instance);

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            handler(request);
    }
}
