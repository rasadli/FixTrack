using System.Globalization;
using FixTrack.Application.Ai;
using FixTrack.Application.Alerts;
using FixTrack.Application.Cases;
using FixTrack.Application.Cases.Contracts;
using FixTrack.Domain.Cases;
using FixTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Infrastructure.Cases;

public sealed class AssessmentService(
    FixTrackDbContext db,
    IAiPredictionClient ai,
    ICaseService cases,
    IAlertNotifier alerts,
    TimeProvider timeProvider) : IAssessmentService
{
    public const string SavedInRangeMessage = "Assessment saved. The estimate is within the AI range.";
    public const string SavedFlaggedMessage = "Assessment saved. The estimate is outside the AI range and needs manager review.";
    public const string SavedWithoutAiMessage = "Assessment saved, but the AI estimate is unavailable.";

    public async Task<CaseResult<CaseChange>> SaveAssessmentAsync(
        Guid caseId, AssessmentRequest request, Guid currentUserId, CancellationToken cancellationToken)
    {
        var repairCase = await db.Cases
            .Include(c => c.Assessment)
            .Include(c => c.AiPrediction)
            .Include(c => c.Review)
            .SingleOrDefaultAsync(c => c.Id == caseId, cancellationToken);
        if (repairCase is null)
        {
            return CaseResult<CaseChange>.NotFound();
        }

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var errors = AssessmentValidator.Validate(request, today);
        if (errors.Count > 0)
        {
            return CaseResult<CaseChange>.Invalid(errors);
        }

        if (repairCase.Status == CaseStatus.Closed)
        {
            return CaseResult<CaseChange>.Conflict("A closed case cannot be assessed.");
        }

        var diagnosis = request.Diagnosis!.Trim();
        var parts = (request.PartsNeeded ?? []).Select(part => part!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var cost = request.EstimatedCost!.Value;
        var days = request.EstimatedDays!.Value;
        var explanation = CaseValidator.Clean(request.Explanation);

        var estimate = await ai.PredictAsync(new AiPredictionRequest(
            repairCase.CaseType,
            repairCase.DeviceCategory,
            repairCase.IssueDescription,
            diagnosis,
            parts,
            request.PartsAvailable!.Value,
            await OpenCasesAsync(repairCase.AssignedTechnicianId ?? currentUserId, cancellationToken)), cancellationToken);

        List<string> reasons = [];
        if (estimate is not null)
        {
            var prediction = repairCase.AiPrediction ??= new AiPrediction { CaseId = caseId, ModelVersion = "" };
            prediction.CostLow = estimate.CostLow;
            prediction.CostHigh = estimate.CostHigh;
            prediction.DaysLow = estimate.DaysLow;
            prediction.DaysHigh = estimate.DaysHigh;
            prediction.Currency = estimate.Currency;
            prediction.ModelVersion = estimate.ModelVersion;
            prediction.PredictedAt = now;

            reasons = prediction.FlagReasonsFor(cost, days);
            if (AssessmentValidator.ExplanationError(explanation, prediction, reasons) is { } explanationError)
            {
                return CaseResult<CaseChange>.Invalid([explanationError]);
            }
        }
        else if (repairCase.AiPrediction is not null)
        {
            // An old prediction belongs to the old estimate, so it is dropped rather than compared with the new one.
            db.Remove(repairCase.AiPrediction);
            repairCase.AiPrediction = null;
        }

        var assessment = repairCase.Assessment ??= new CaseAssessment { CaseId = caseId, Diagnosis = "" };
        assessment.Diagnosis = diagnosis;
        assessment.RepairNotes = request.RepairNotes?.Trim() ?? "";
        assessment.PartsNeeded = parts;
        assessment.PartsAvailable = request.PartsAvailable!.Value;
        assessment.EstimatedCost = cost;
        assessment.EstimatedDays = days;
        assessment.Explanation = explanation;
        assessment.Flagged = reasons.Count > 0;
        assessment.FlagReasons = reasons;
        assessment.AssessedById = currentUserId;
        assessment.AssessedAt = now;

        if (repairCase.Review is not null)
        {
            db.Remove(repairCase.Review);
            repairCase.Review = null;
        }

        repairCase.EstimatedCompletionDate = request.EstimatedCompletionDate ?? today.AddDays(days);
        repairCase.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        if (assessment.Flagged)
        {
            alerts.Notify(new Alert(AlertKind.Review,
                ReviewAlertText(repairCase.TrackingCode, cost, days, repairCase.AiPrediction!, reasons), now));
        }
        else if (estimate is null)
        {
            alerts.Notify(new Alert(AlertKind.Ai, AiFallbackAlertText(repairCase.TrackingCode), now));
        }

        var message = estimate is null ? SavedWithoutAiMessage
            : assessment.Flagged ? SavedFlaggedMessage
            : SavedInRangeMessage;
        return CaseResult<CaseChange>.Ok(new CaseChange((await cases.GetAsync(caseId, cancellationToken))!, message));
    }

    public async Task<CaseResult<CaseChange>> ReviewAsync(
        Guid caseId, ReviewRequest request, Guid currentUserId, CancellationToken cancellationToken)
    {
        var repairCase = await db.Cases
            .Include(c => c.Assessment)
            .Include(c => c.Review)
            .SingleOrDefaultAsync(c => c.Id == caseId, cancellationToken);
        if (repairCase is null)
        {
            return CaseResult<CaseChange>.NotFound();
        }

        var errors = AssessmentValidator.Validate(request);
        if (errors.Count > 0)
        {
            return CaseResult<CaseChange>.Invalid(errors);
        }

        if (repairCase.Status == CaseStatus.Closed)
        {
            return CaseResult<CaseChange>.Conflict("A closed case cannot be reviewed.");
        }

        if (repairCase.Assessment is not { Flagged: true })
        {
            return CaseResult<CaseChange>.Conflict("This case has no flagged estimate to review.");
        }

        if (repairCase.Review is not null)
        {
            return CaseResult<CaseChange>.Conflict("This estimate has already been reviewed. A new assessment needs a new review.");
        }

        var now = timeProvider.GetUtcNow();
        var decision = request.Decision!.Value;
        repairCase.Review = new ManagerReview
        {
            CaseId = caseId,
            Decision = decision,
            Note = request.Note!.Trim(),
            ReviewedById = currentUserId,
            ReviewedAt = now
        };
        repairCase.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        var message = decision == ReviewDecision.Approved
            ? "Estimate approved."
            : "Estimate rejected. The technician needs to submit a new assessment.";
        return CaseResult<CaseChange>.Ok(new CaseChange((await cases.GetAsync(caseId, cancellationToken))!, message));
    }

    public static string ReviewAlertText(
        string trackingCode, decimal cost, decimal days, AiPrediction range, IReadOnlyList<string> reasons) =>
        string.Create(CultureInfo.InvariantCulture,
            $"[REVIEW] Case {trackingCode} has an estimate outside the AI range and requires manager review. " +
            $"Estimate: {cost:0.00} {range.Currency}, {days:0.#} days; " +
            $"AI range: {range.CostLow:0.00}–{range.CostHigh:0.00} {range.Currency}, {range.DaysLow:0.#}–{range.DaysHigh:0.#} days. " +
            $"Reasons: {string.Join(", ", reasons)}.");

    public static string AiFallbackAlertText(string trackingCode) =>
        $"[AI] Case {trackingCode} was assessed without an AI range because the AI service gave no valid answer. " +
        "AI fallbacks: 1 (threshold: every fallback is reported).";

    private Task<int> OpenCasesAsync(Guid technicianId, CancellationToken cancellationToken) =>
        db.Cases.CountAsync(c => c.AssignedTechnicianId == technicianId &&
                                 c.Status != CaseStatus.ReadyForPickup && c.Status != CaseStatus.Closed, cancellationToken);
}
