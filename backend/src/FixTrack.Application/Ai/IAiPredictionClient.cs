using FixTrack.Domain.Cases;

namespace FixTrack.Application.Ai;

// Body of POST /predict on the AI service (docs/AI_SERVICE_CONTRACT.md).
public sealed record AiPredictionRequest(
    CaseType CaseType,
    DeviceCategory DeviceCategory,
    string IssueDescription,
    string Diagnosis,
    IReadOnlyList<string> PartsNeeded,
    bool PartsAvailable,
    int TechnicianOpenCases);

public sealed record AiEstimate(
    decimal CostLow,
    decimal CostHigh,
    decimal DaysLow,
    decimal DaysHigh,
    string Currency,
    string ModelVersion);

public interface IAiPredictionClient
{
    // Returns null when the AI service is down, slow or answers with something unusable; the caller saves without it.
    Task<AiEstimate?> PredictAsync(AiPredictionRequest request, CancellationToken cancellationToken);
}
