using FixTrack.Domain.Users;

namespace FixTrack.Domain.Cases;

public sealed class RepairCase
{
    public Guid Id { get; init; }

    public required string TrackingCode { get; init; }

    public required CaseType CaseType { get; set; }

    public required CaseStatus Status { get; set; }

    public required string CustomerName { get; set; }

    public required string CustomerPhone { get; set; }

    public string? CustomerEmail { get; set; }

    public required DeviceCategory DeviceCategory { get; set; }

    public required string Device { get; set; }

    public required string IssueDescription { get; set; }

    public Guid? AssignedTechnicianId { get; set; }

    public User? AssignedTechnician { get; set; }

    public Guid CreatedById { get; init; }

    public User CreatedBy { get; init; } = null!;

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public DateOnly? EstimatedCompletionDate { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public CaseOutcome? Outcome { get; set; }

    public CaseAssessment? Assessment { get; set; }

    public AiPrediction? AiPrediction { get; set; }

    public ManagerReview? Review { get; set; }

    public List<StatusChange> StatusHistory { get; init; } = [];

    // A closed case can no longer be reviewed, so it never waits for review.
    public bool NeedsReview => Assessment is { Flagged: true } && Review is null && Status != CaseStatus.Closed;

    public bool IsOverdue(DateOnly today) =>
        EstimatedCompletionDate < today && Status is not (CaseStatus.ReadyForPickup or CaseStatus.Closed);
}
