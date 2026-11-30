using System.Text.RegularExpressions;
using FixTrack.Application.Cases.Contracts;
using FixTrack.Application.Common;
using FixTrack.Domain.Cases;

namespace FixTrack.Application.Cases;

// Field rules for case requests. Lengths match the database columns.
public static partial class CaseValidator
{
    public const int CustomerNameMinLength = 2;
    public const int CustomerNameMaxLength = 100;
    public const int EmailMaxLength = 254;
    public const int DeviceMinLength = 2;
    public const int DeviceMaxLength = 100;
    public const int IssueDescriptionMinLength = 10;
    public const int IssueDescriptionMaxLength = 1000;
    public const int NoteMaxLength = 500;

    public static List<FieldError> Validate(CaseRequest request)
    {
        var errors = new List<FieldError>();

        Required(errors, "caseType", request.CaseType);

        if (request.Customer is null)
        {
            errors.Add(new FieldError("customer", "customer is required."));
        }
        else
        {
            Text(errors, "customer.name", request.Customer.Name, CustomerNameMinLength, CustomerNameMaxLength);

            if (string.IsNullOrWhiteSpace(request.Customer.Phone))
            {
                errors.Add(new FieldError("customer.phone", "customer.phone is required."));
            }
            else if (!PhonePattern().IsMatch(request.Customer.Phone.Trim()))
            {
                errors.Add(new FieldError("customer.phone",
                    "customer.phone must contain 7 to 15 digits and may start with + (spaces, dashes and brackets are allowed)."));
            }

            var email = request.Customer.Email?.Trim();
            if (!string.IsNullOrEmpty(email) && (email.Length > EmailMaxLength || !EmailPattern().IsMatch(email)))
            {
                errors.Add(new FieldError("customer.email", "customer.email must be a valid email address."));
            }
        }

        Required(errors, "deviceCategory", request.DeviceCategory);
        Text(errors, "device", request.Device, DeviceMinLength, DeviceMaxLength);
        Text(errors, "issueDescription", request.IssueDescription, IssueDescriptionMinLength, IssueDescriptionMaxLength);

        return errors;
    }

    public static List<FieldError> Validate(ChangeStatusRequest request)
    {
        var errors = new List<FieldError>();

        Required(errors, "status", request.Status);
        if (request.Status == CaseStatus.Closed)
        {
            errors.Add(new FieldError("status", "Use POST /api/v1/cases/{id}/close to close a case."));
        }

        Note(errors, request.Note);
        return errors;
    }

    public static List<FieldError> Validate(CloseCaseRequest request)
    {
        var errors = new List<FieldError>();
        Required(errors, "outcome", request.Outcome);
        return errors;
    }

    // Removes surrounding spaces and turns blank strings into null.
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // Keeps only + and digits, so "+994 (50) 123-45-67" is stored and searched as "+994501234567".
    public static string NormalizePhone(string phone) =>
        string.Concat(phone.Trim().Where((character, index) => char.IsAsciiDigit(character) || (character == '+' && index == 0)));

    private static void Note(List<FieldError> errors, string? note)
    {
        if (note is not null && note.Trim().Length > NoteMaxLength)
        {
            errors.Add(new FieldError("note", $"note must be at most {NoteMaxLength} characters."));
        }
    }

    private static void Required<TEnum>(List<FieldError> errors, string field, TEnum? value) where TEnum : struct, Enum
    {
        if (value is null)
        {
            errors.Add(new FieldError(field, $"{field} is required."));
        }
        else if (!Enum.IsDefined(value.Value))
        {
            errors.Add(new FieldError(field, $"{field} must be one of: {string.Join(", ", Enum.GetNames<TEnum>())}."));
        }
    }

    private static void Text(List<FieldError> errors, string field, string? value, int min, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(new FieldError(field, $"{field} is required."));
            return;
        }

        var length = value.Trim().Length;
        if (length < min || length > max)
        {
            errors.Add(new FieldError(field, $"{field} must be between {min} and {max} characters."));
        }
    }

    // + only at the start, then 7–15 digits (E.164 allows at most 15) mixed with spaces, dashes and brackets.
    [GeneratedRegex(@"^\+?(?:[\s\-()]*\d){7,15}[\s\-()]*$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();
}
