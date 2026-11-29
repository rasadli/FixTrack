using FixTrack.Domain.Users;

namespace FixTrack.Domain.Cases;

public sealed class CaseAssessment
{
    public Guid CaseId { get; init; }

    public required string Diagnosis { get; set; }

    public string RepairNotes { get; set; } = "";

    public List<string> PartsNeeded { get; set; } = [];

    public bool PartsAvailable { get; set; }

    public decimal EstimatedCost { get; set; }

    public int EstimatedDays { get; set; }

    public string? Explanation { get; set; }

    public bool Flagged { get; set; }

    public List<string> FlagReasons { get; set; } = [];

    public Guid AssessedById { get; set; }

    public User AssessedBy { get; set; } = null!;

    public DateTimeOffset AssessedAt { get; set; }
}
