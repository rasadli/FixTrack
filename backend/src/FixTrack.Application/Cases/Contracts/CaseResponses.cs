using System.Text.Json.Serialization;
using FixTrack.Domain.Cases;

namespace FixTrack.Application.Cases.Contracts;

// Shapes follow docs/API_V2.md. Optional case fields are always written (as null) so the frontend sees a stable shape.

public sealed record PersonRef(Guid Id, string Name);

public sealed record CustomerResponse(
    string Name,
    string Phone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Email);

public sealed record AssessmentResponse(
    string Diagnosis,
    string RepairNotes,
    IReadOnlyList<string> PartsNeeded,
    bool PartsAvailable,
    decimal EstimatedCost,
    int EstimatedDays,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Explanation,
    bool Flagged,
    IReadOnlyList<string> FlagReasons,
    PersonRef AssessedBy,
    DateTimeOffset AssessedAt);

public sealed record AiPredictionResponse(
    decimal CostLow,
    decimal CostHigh,
    decimal DaysLow,
    decimal DaysHigh,
    string Currency,
    string ModelVersion,
    DateTimeOffset PredictedAt);

public sealed record ReviewResponse(ReviewDecision Decision, string Note, PersonRef ReviewedBy, DateTimeOffset ReviewedAt);

public sealed record StatusChangeResponse(
    CaseStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Note,
    PersonRef ChangedBy,
    DateTimeOffset ChangedAt);

// GET /cases/{id} and the result of every change.
public sealed record CaseResponse(
    Guid Id,
    string TrackingCode,
    CaseType CaseType,
    CaseStatus Status,
    CustomerResponse Customer,
    DeviceCategory DeviceCategory,
    string Device,
    string IssueDescription,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] PersonRef? AssignedTechnician,
    DateTimeOffset CreatedAt,
    PersonRef CreatedBy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateOnly? EstimatedCompletionDate,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? CompletedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? ClosedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] CaseOutcome? Outcome,
    bool IsOverdue,
    bool NeedsReview,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] AssessmentResponse? Assessment,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] AiPredictionResponse? AiPrediction,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ReviewResponse? Review,
    IReadOnlyList<StatusChangeResponse> StatusHistory);

// One row of GET /cases: enough for the case table, without history or assessment details.
public sealed record CaseSummaryResponse(
    Guid Id,
    string TrackingCode,
    CaseType CaseType,
    CaseStatus Status,
    CustomerResponse Customer,
    DeviceCategory DeviceCategory,
    string Device,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] PersonRef? AssignedTechnician,
    DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateOnly? EstimatedCompletionDate,
    bool IsOverdue,
    bool NeedsReview);

public sealed record PublicStatusResponse(CaseStatus Status, DateTimeOffset At);

// GET /public/track/{trackingCode}: no customer data and no staff names (FR-06).
public sealed record PublicTrackingResponse(
    string TrackingCode,
    CaseType CaseType,
    string Device,
    CaseStatus Status,
    DateTimeOffset CreatedAt,
    DateOnly? EstimatedCompletionDate,
    decimal? EstimatedCost,
    CaseOutcome? Outcome,
    DateTimeOffset? ClosedAt,
    IReadOnlyList<PublicStatusResponse> StatusHistory);
