using FixTrack.Application.Cases.Contracts;
using FixTrack.Application.Common;

namespace FixTrack.Application.Cases;

public sealed record EvidenceResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string? Note,
    PersonRef UploadedBy,
    DateTimeOffset UploadedAt);

/// <summary>An uploaded file as the API received it, before validation.</summary>
public sealed record EvidenceUpload(string? FileName, byte[] Data, string? Note);

public sealed record EvidenceFile(string FileName, string ContentType, byte[] Data);

public interface IEvidenceService
{
    Task<CaseResult<IReadOnlyList<EvidenceResponse>>> ListAsync(Guid caseId, CancellationToken cancellationToken);

    Task<CaseResult<EvidenceResponse>> AddAsync(Guid caseId, EvidenceUpload upload, Guid currentUserId, CancellationToken cancellationToken);

    Task<EvidenceFile?> GetFileAsync(Guid caseId, Guid evidenceId, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid caseId, Guid evidenceId, CancellationToken cancellationToken);
}

/// <summary>
/// Checks an evidence upload. The file type is decided from the file's first bytes, not from the name or
/// the type the browser sent, so a renamed file cannot pass as a photo.
/// </summary>
public static class EvidenceValidator
{
    public const int MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxFilesPerCase = 20;
    public const int MaxFileNameLength = 200;
    public const int MaxNoteLength = 500;

    public const string AllowedTypesText = "JPEG, PNG or PDF";

    public static (string? ContentType, IReadOnlyList<FieldError> Errors) Validate(EvidenceUpload upload)
    {
        var errors = new List<FieldError>();
        string? contentType = null;

        if (upload.Data.Length == 0)
        {
            errors.Add(new FieldError("file", "file is required and must not be empty."));
        }
        else if (upload.Data.Length > MaxFileBytes)
        {
            errors.Add(new FieldError("file", $"file must be at most {MaxFileBytes / (1024 * 1024)} MB."));
        }
        else
        {
            contentType = DetectContentType(upload.Data);
            if (contentType is null)
            {
                errors.Add(new FieldError("file", $"file must be a {AllowedTypesText} file."));
            }
        }

        if (upload.Note?.Trim().Length > MaxNoteLength)
        {
            errors.Add(new FieldError("note", $"note must be at most {MaxNoteLength} characters."));
        }

        return (contentType, errors);
    }

    public static string CleanFileName(string? fileName, string contentType)
    {
        // Keep only the last path segment and drop control characters.
        var name = (fileName ?? "").Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();

        if (name.Length == 0)
        {
            name = "evidence" + contentType switch
            {
                "image/jpeg" => ".jpg",
                "image/png" => ".png",
                _ => ".pdf"
            };
        }

        return name.Length <= MaxFileNameLength ? name : name[..MaxFileNameLength];
    }

    public static string? DetectContentType(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        if (data.StartsWith("%PDF-"u8))
        {
            return "application/pdf";
        }

        return null;
    }
}
