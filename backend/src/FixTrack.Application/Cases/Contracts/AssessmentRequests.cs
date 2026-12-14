using FixTrack.Domain.Cases;

namespace FixTrack.Application.Cases.Contracts;

public sealed record AssessmentRequest(
    string? Diagnosis,
    string? RepairNotes,
    List<string?>? PartsNeeded,
    bool? PartsAvailable,
    decimal? EstimatedCost,
    int? EstimatedDays,
    DateOnly? EstimatedCompletionDate,
    string? Explanation);

public sealed record ReviewRequest(ReviewDecision? Decision, string? Note);

public sealed record CaseChange(CaseResponse Case, string Message);
