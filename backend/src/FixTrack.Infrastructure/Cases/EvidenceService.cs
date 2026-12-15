using FixTrack.Application.Cases;
using FixTrack.Application.Cases.Contracts;
using FixTrack.Domain.Cases;
using FixTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Infrastructure.Cases;

public sealed class EvidenceService(FixTrackDbContext db, TimeProvider timeProvider) : IEvidenceService
{
    public async Task<CaseResult<IReadOnlyList<EvidenceResponse>>> ListAsync(Guid caseId, CancellationToken cancellationToken)
    {
        if (!await db.Cases.AnyAsync(c => c.Id == caseId, cancellationToken))
        {
            return CaseResult<IReadOnlyList<EvidenceResponse>>.NotFound();
        }

        // Project without the file bytes so the list stays small.
        var items = await db.Evidence
            .Where(e => e.CaseId == caseId)
            .OrderBy(e => e.UploadedAt)
            .Select(e => new EvidenceResponse(e.Id, e.FileName, e.ContentType, e.SizeBytes, e.Note,
                new PersonRef(e.UploadedBy.Id, e.UploadedBy.Name), e.UploadedAt))
            .ToListAsync(cancellationToken);

        return CaseResult<IReadOnlyList<EvidenceResponse>>.Ok(items);
    }

    public async Task<CaseResult<EvidenceResponse>> AddAsync(
        Guid caseId, EvidenceUpload upload, Guid currentUserId, CancellationToken cancellationToken)
    {
        var status = await db.Cases.Where(c => c.Id == caseId).Select(c => (CaseStatus?)c.Status)
            .SingleOrDefaultAsync(cancellationToken);
        if (status is null)
        {
            return CaseResult<EvidenceResponse>.NotFound();
        }

        var (contentType, errors) = EvidenceValidator.Validate(upload);
        if (errors.Count > 0)
        {
            return CaseResult<EvidenceResponse>.Invalid(errors);
        }

        if (status == CaseStatus.Closed)
        {
            return CaseResult<EvidenceResponse>.Conflict("A closed case cannot receive new evidence.");
        }

        if (await db.Evidence.CountAsync(e => e.CaseId == caseId, cancellationToken) >= EvidenceValidator.MaxFilesPerCase)
        {
            return CaseResult<EvidenceResponse>.Conflict(
                $"A case can have at most {EvidenceValidator.MaxFilesPerCase} evidence files.");
        }

        var uploader = await db.Users.SingleAsync(u => u.Id == currentUserId, cancellationToken);
        var note = string.IsNullOrWhiteSpace(upload.Note) ? null : upload.Note.Trim();
        var evidence = new CaseEvidence
        {
            Id = Guid.NewGuid(),
            CaseId = caseId,
            FileName = EvidenceValidator.CleanFileName(upload.FileName, contentType!),
            ContentType = contentType!,
            SizeBytes = upload.Data.Length,
            Data = upload.Data,
            Note = note,
            UploadedById = uploader.Id,
            UploadedAt = timeProvider.GetUtcNow()
        };

        db.Evidence.Add(evidence);
        await db.SaveChangesAsync(cancellationToken);

        return CaseResult<EvidenceResponse>.Ok(new EvidenceResponse(evidence.Id, evidence.FileName, evidence.ContentType,
            evidence.SizeBytes, evidence.Note, new PersonRef(uploader.Id, uploader.Name), evidence.UploadedAt));
    }

    public Task<EvidenceFile?> GetFileAsync(Guid caseId, Guid evidenceId, CancellationToken cancellationToken) =>
        db.Evidence
            .Where(e => e.CaseId == caseId && e.Id == evidenceId)
            .Select(e => new EvidenceFile(e.FileName, e.ContentType, e.Data))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> DeleteAsync(Guid caseId, Guid evidenceId, CancellationToken cancellationToken) =>
        await db.Evidence.Where(e => e.CaseId == caseId && e.Id == evidenceId).ExecuteDeleteAsync(cancellationToken) > 0;
}
