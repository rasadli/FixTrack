using FixTrack.Application.Cases.Contracts;
using FixTrack.Domain.Cases;
using FixTrack.Domain.Users;

namespace FixTrack.Application.Cases;

// Builds responses from a case loaded with its people, assessment, prediction, review and history.
public static class CaseMapper
{
    public static CaseResponse ToResponse(RepairCase c, DateOnly today) => new(
        c.Id,
        c.TrackingCode,
        c.CaseType,
        c.Status,
        new CustomerResponse(c.CustomerName, c.CustomerPhone, c.CustomerEmail),
        c.DeviceCategory,
        c.Device,
        c.IssueDescription,
        Person(c.AssignedTechnician),
        c.CreatedAt,
        Person(c.CreatedBy)!,
        c.UpdatedAt,
        c.EstimatedCompletionDate,
        c.CompletedAt,
        c.ClosedAt,
        c.Outcome,
        c.IsOverdue(today),
        c.NeedsReview,
        c.Assessment is { } a
            ? new AssessmentResponse(a.Diagnosis, a.RepairNotes, a.PartsNeeded, a.PartsAvailable, a.EstimatedCost, a.EstimatedDays,
                a.Explanation, a.Flagged, a.FlagReasons, Person(a.AssessedBy)!, a.AssessedAt)
            : null,
        c.AiPrediction is { } p
            ? new AiPredictionResponse(p.CostLow, p.CostHigh, p.DaysLow, p.DaysHigh, p.Currency, p.ModelVersion, p.PredictedAt)
            : null,
        c.Review is { } r ? new ReviewResponse(r.Decision, r.Note, Person(r.ReviewedBy)!, r.ReviewedAt) : null,
        c.StatusHistory
            .OrderBy(s => s.ChangedAt).ThenBy(s => s.Id)
            .Select(s => new StatusChangeResponse(s.Status, s.Note, Person(s.ChangedBy)!, s.ChangedAt))
            .ToList());

    public static PublicTrackingResponse ToPublic(RepairCase c) => new(
        c.TrackingCode,
        c.CaseType,
        c.Device,
        c.Status,
        c.CreatedAt,
        c.EstimatedCompletionDate,
        PublicCost(c),
        c.Outcome,
        c.ClosedAt,
        c.StatusHistory
            .OrderBy(s => s.ChangedAt).ThenBy(s => s.Id)
            .Select(s => new PublicStatusResponse(s.Status, s.ChangedAt))
            .ToList());

    // A flagged estimate is shown to the customer only after a manager approves it.
    private static decimal? PublicCost(RepairCase c) => c.Assessment switch
    {
        null => null,
        { Flagged: false } => c.Assessment.EstimatedCost,
        _ when c.Review?.Decision == ReviewDecision.Approved => c.Assessment.EstimatedCost,
        _ => null
    };

    private static PersonRef? Person(User? user) => user is null ? null : new PersonRef(user.Id, user.Name);
}
