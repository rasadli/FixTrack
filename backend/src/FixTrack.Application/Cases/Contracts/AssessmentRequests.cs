using FixTrack.Domain.Cases;

namespace FixTrack.Application.Cases.Contracts;

// Body of PUT /cases/{id}/assessment. Saving again replaces the assessment and asks the AI service again.
public sealed record AssessmentRequest(
    string? Diagnosis,
    string? RepairNotes,
    List<string?>? PartsNeeded,
    bool? PartsAvailable,
    decimal? EstimatedCost,
    int? EstimatedDays,
    DateOnly? EstimatedCompletionDate,
    string? Explanation);

// Body of POST /cases/{id}/review.
public sealed record ReviewRequest(ReviewDecision? Decision, string? Note);

// A saved change plus the message for the response envelope (it differs when the AI estimate is missing or the case is flagged).
public sealed record CaseChange(CaseResponse Case, string Message);
