using FixTrack.Domain.Users;

namespace FixTrack.Domain.Cases;

public sealed class ManagerReview
{
    public Guid CaseId { get; init; }

    public required ReviewDecision Decision { get; set; }

    public required string Note { get; set; }

    public Guid ReviewedById { get; set; }

    public User ReviewedBy { get; set; } = null!;

    public DateTimeOffset ReviewedAt { get; set; }
}
