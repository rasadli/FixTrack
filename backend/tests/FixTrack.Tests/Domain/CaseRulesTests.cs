using FixTrack.Domain.Cases;

namespace FixTrack.Tests.Domain;

public sealed class CaseRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    [Theory]
    [InlineData(CaseStatus.Diagnosing, -1, true)]
    [InlineData(CaseStatus.InRepair, -5, true)]
    [InlineData(CaseStatus.AwaitingParts, 0, false)]
    [InlineData(CaseStatus.InRepair, 2, false)]
    [InlineData(CaseStatus.ReadyForPickup, -3, false)]
    [InlineData(CaseStatus.Closed, -3, false)]
    public void IsOverdue_OnlyWhenDatePassedAndCaseStillInProgress(CaseStatus status, int daysFromToday, bool expected)
    {
        var repairCase = NewCase(status);
        repairCase.EstimatedCompletionDate = Today.AddDays(daysFromToday);

        Assert.Equal(expected, repairCase.IsOverdue(Today));
    }

    [Fact]
    public void IsOverdue_FalseWithoutEstimatedDate()
    {
        Assert.False(NewCase(CaseStatus.InRepair).IsOverdue(Today));
    }

    [Fact]
    public void NeedsReview_OnlyForOpenCaseWithFlaggedAssessmentAndNoReview()
    {
        var notAssessed = NewCase(CaseStatus.Diagnosing);
        var inRange = NewCase(CaseStatus.InRepair);
        inRange.Assessment = Assessment(flagged: false);
        var flagged = NewCase(CaseStatus.InRepair);
        flagged.Assessment = Assessment(flagged: true);
        var reviewed = NewCase(CaseStatus.InRepair);
        reviewed.Assessment = Assessment(flagged: true);
        reviewed.Review = new ManagerReview { Decision = ReviewDecision.Approved, Note = "OK." };
        var closed = NewCase(CaseStatus.Closed);
        closed.Assessment = Assessment(flagged: true);

        Assert.False(notAssessed.NeedsReview);
        Assert.False(inRange.NeedsReview);
        Assert.True(flagged.NeedsReview);
        Assert.False(reviewed.NeedsReview);
        Assert.False(closed.NeedsReview);
    }

    [Theory]
    [InlineData(100, 4, new string[0])]
    [InlineData(80, 2, new string[0])]
    [InlineData(170, 6, new string[0])]
    [InlineData(79.99, 4, new[] { FlagReasons.CostBelowRange })]
    [InlineData(200, 4, new[] { FlagReasons.CostAboveRange })]
    [InlineData(100, 1, new[] { FlagReasons.DaysBelowRange })]
    [InlineData(100, 9, new[] { FlagReasons.DaysAboveRange })]
    [InlineData(500, 10, new[] { FlagReasons.CostAboveRange, FlagReasons.DaysAboveRange })]
    public void FlagReasonsFor_RangeBoundsAreInclusive(double cost, double days, string[] expected)
    {
        var prediction = new AiPrediction { CostLow = 80, CostHigh = 170, DaysLow = 2, DaysHigh = 6, ModelVersion = "gbr-q-1" };

        Assert.Equal(expected, prediction.FlagReasonsFor((decimal)cost, (decimal)days));
    }

    private static RepairCase NewCase(CaseStatus status) => new()
    {
        TrackingCode = "FT-TEST",
        CaseType = CaseType.Repair,
        Status = status,
        CustomerName = "Test Customer",
        CustomerPhone = "+994500000000",
        DeviceCategory = DeviceCategory.Laptop,
        Device = "Test Laptop",
        IssueDescription = "Test issue description."
    };

    private static CaseAssessment Assessment(bool flagged) => new() { Diagnosis = "Test diagnosis.", Flagged = flagged };
}
