using FixTrack.Application.Cases.Contracts;
using FixTrack.Application.Common;
using FixTrack.Domain.Cases;

namespace FixTrack.Application.Cases;

public static class AssessmentValidator
{
    public const int DiagnosisMinLength = 5;
    public const int DiagnosisMaxLength = 1000;
    public const int RepairNotesMaxLength = 2000;
    public const int MaxParts = 20;
    public const int PartMaxLength = 50;
    public const decimal MaxCost = 100_000m;
    public const int MaxDays = 365;
    public const int ExplanationMinLength = 20;
    public const int ExplanationMaxLength = 1000;
    public const int ReviewNoteMinLength = 5;
    public const int ReviewNoteMaxLength = 1000;

    public static List<FieldError> Validate(AssessmentRequest request, DateOnly today)
    {
        var errors = new List<FieldError>();

        var diagnosis = request.Diagnosis?.Trim();
        if (string.IsNullOrEmpty(diagnosis))
        {
            errors.Add(new FieldError("diagnosis", "diagnosis is required."));
        }
        else if (diagnosis.Length is < DiagnosisMinLength or > DiagnosisMaxLength)
        {
            errors.Add(new FieldError("diagnosis", $"diagnosis must be between {DiagnosisMinLength} and {DiagnosisMaxLength} characters."));
        }

        if (request.RepairNotes?.Trim().Length > RepairNotesMaxLength)
        {
            errors.Add(new FieldError("repairNotes", $"repairNotes must be at most {RepairNotesMaxLength} characters."));
        }

        if (request.PartsNeeded is { } parts &&
            (parts.Count > MaxParts || parts.Any(part => string.IsNullOrWhiteSpace(part) || part.Trim().Length > PartMaxLength)))
        {
            errors.Add(new FieldError("partsNeeded",
                $"partsNeeded must have at most {MaxParts} items, each 1 to {PartMaxLength} characters."));
        }

        if (request.PartsAvailable is null)
        {
            errors.Add(new FieldError("partsAvailable", "partsAvailable is required."));
        }

        if (request.EstimatedCost is not { } cost)
        {
            errors.Add(new FieldError("estimatedCost", "estimatedCost is required."));
        }
        else if (cost < 0 || cost > MaxCost || decimal.Round(cost, 2) != cost)
        {
            errors.Add(new FieldError("estimatedCost", $"estimatedCost must be between 0 and {MaxCost:0} with at most 2 decimals."));
        }

        if (request.EstimatedDays is not { } days)
        {
            errors.Add(new FieldError("estimatedDays", "estimatedDays is required."));
        }
        else if (days is < 0 or > MaxDays)
        {
            errors.Add(new FieldError("estimatedDays", $"estimatedDays must be between 0 and {MaxDays}."));
        }

        if (request.EstimatedCompletionDate is { } date && (date < today || date > today.AddDays(MaxDays)))
        {
            errors.Add(new FieldError("estimatedCompletionDate", $"estimatedCompletionDate must be between today and {MaxDays} days from now."));
        }

        if (request.Explanation?.Trim().Length > ExplanationMaxLength)
        {
            errors.Add(new FieldError("explanation", $"explanation must be at most {ExplanationMaxLength} characters."));
        }

        return errors;
    }

    // FR-09–12: an estimate outside the AI range must be explained before it can be saved.
    public static FieldError? ExplanationError(string? explanation, AiPrediction prediction, IReadOnlyList<string> reasons)
    {
        if (reasons.Count == 0 || explanation?.Trim().Length >= ExplanationMinLength)
        {
            return null;
        }

        return new FieldError("explanation",
            $"explanation is required (at least {ExplanationMinLength} characters) because the estimate is outside the AI range " +
            $"({string.Join(", ", reasons)}): cost {prediction.CostLow:0.##}–{prediction.CostHigh:0.##} {prediction.Currency}, " +
            $"days {prediction.DaysLow:0.#}–{prediction.DaysHigh:0.#}.");
    }

    public static List<FieldError> Validate(ReviewRequest request)
    {
        var errors = new List<FieldError>();

        if (request.Decision is null)
        {
            errors.Add(new FieldError("decision", "decision is required."));
        }
        else if (!Enum.IsDefined(request.Decision.Value))
        {
            errors.Add(new FieldError("decision", $"decision must be one of: {string.Join(", ", Enum.GetNames<ReviewDecision>())}."));
        }

        var note = request.Note?.Trim();
        if (string.IsNullOrEmpty(note))
        {
            errors.Add(new FieldError("note", "note is required."));
        }
        else if (note.Length is < ReviewNoteMinLength or > ReviewNoteMaxLength)
        {
            errors.Add(new FieldError("note", $"note must be between {ReviewNoteMinLength} and {ReviewNoteMaxLength} characters."));
        }

        return errors;
    }
}
