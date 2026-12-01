namespace FixTrack.Domain.Cases;

public sealed class AiPrediction
{
    public const string DefaultCurrency = "AZN";

    public Guid CaseId { get; init; }

    public decimal CostLow { get; set; }

    public decimal CostHigh { get; set; }

    public decimal DaysLow { get; set; }

    public decimal DaysHigh { get; set; }

    public string Currency { get; set; } = DefaultCurrency;

    public required string ModelVersion { get; set; }

    public DateTimeOffset PredictedAt { get; set; }

    // An estimate is flagged when its cost or its duration falls outside the predicted range.
    public List<string> FlagReasonsFor(decimal estimatedCost, decimal estimatedDays)
    {
        var reasons = new List<string>();

        if (estimatedCost < CostLow)
        {
            reasons.Add(FlagReasons.CostBelowRange);
        }
        else if (estimatedCost > CostHigh)
        {
            reasons.Add(FlagReasons.CostAboveRange);
        }

        if (estimatedDays < DaysLow)
        {
            reasons.Add(FlagReasons.DaysBelowRange);
        }
        else if (estimatedDays > DaysHigh)
        {
            reasons.Add(FlagReasons.DaysAboveRange);
        }

        return reasons;
    }
}
