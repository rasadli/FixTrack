using FixTrack.Domain.Users;

namespace FixTrack.Domain.Cases;

public sealed class StatusChange
{
    public long Id { get; init; }

    public Guid CaseId { get; init; }

    public required CaseStatus Status { get; init; }

    public string? Note { get; init; }

    public Guid ChangedById { get; init; }

    public User ChangedBy { get; init; } = null!;

    public DateTimeOffset ChangedAt { get; init; }
}
