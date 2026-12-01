using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FixTrack.Application.Ai;
using Microsoft.Extensions.Logging;

namespace FixTrack.Infrastructure.Ai;

// HttpClient for the Python AI service. Base address and timeout are set where it is registered (AiService settings).
public sealed class AiPredictionClient(HttpClient http, ILogger<AiPredictionClient> logger) : IAiPredictionClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<AiEstimate?> PredictAsync(AiPredictionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            // A buffered body with Content-Length; PostAsJsonAsync streams it chunked, which some Python servers cannot read.
            using var content = new StringContent(JsonSerializer.Serialize(request, JsonOptions), System.Text.Encoding.UTF8, "application/json");
            using var response = await http.PostAsync("predict", content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI service answered {StatusCode}; saving the assessment without a prediction.", (int)response.StatusCode);
                return null;
            }

            var body = await response.Content.ReadFromJsonAsync<PredictResponse>(JsonOptions, cancellationToken);
            var estimate = body?.Data;
            if (body?.Success != true || estimate is null || !IsUsable(estimate))
            {
                logger.LogWarning("AI service returned an unusable prediction; saving the assessment without it.");
                return null;
            }

            return estimate with
            {
                Currency = string.IsNullOrWhiteSpace(estimate.Currency) ? "AZN" : estimate.Currency.Trim().ToUpperInvariant(),
                ModelVersion = string.IsNullOrWhiteSpace(estimate.ModelVersion) ? "unknown" : estimate.ModelVersion.Trim()
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or NotSupportedException
                                              || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // TaskCanceledException without our token being cancelled means the HttpClient timeout fired.
            logger.LogWarning("AI service is unavailable ({Reason}); saving the assessment without a prediction.", exception.GetType().Name);
            return null;
        }
    }

    // The contract promises 0 ≤ low ≤ high; the database stores cost as numeric(10,2) and days as numeric(6,1).
    private static bool IsUsable(AiEstimate estimate) =>
        estimate.CostLow >= 0 && estimate.CostLow <= estimate.CostHigh && estimate.CostHigh < 100_000_000m &&
        estimate.DaysLow >= 0 && estimate.DaysLow <= estimate.DaysHigh && estimate.DaysHigh < 100_000m &&
        (estimate.Currency?.Trim().Length ?? 0) <= 3 && (estimate.ModelVersion?.Length ?? 0) <= 50;

    private sealed record PredictResponse(bool Success, AiEstimate? Data);
}
