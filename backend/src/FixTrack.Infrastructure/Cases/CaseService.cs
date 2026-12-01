using System.Security.Cryptography;
using FixTrack.Application.Cases;
using FixTrack.Application.Cases.Contracts;
using FixTrack.Application.Common;
using FixTrack.Domain.Cases;
using FixTrack.Domain.Users;
using FixTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Infrastructure.Cases;

public sealed class CaseService(FixTrackDbContext db, TimeProvider timeProvider) : ICaseService
{
    // No 0/O or 1/I, so codes are easy to read out over the phone. 32^4 ≈ 1 million codes.
    private const string TrackingAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const int TrackingCodeAttempts = 10;

    private DateTimeOffset Now => timeProvider.GetUtcNow();

    private DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);

    public async Task<(IReadOnlyList<CaseSummaryResponse> Items, int Total)> ListAsync(
        CaseFilter filter, Guid currentUserId, CancellationToken cancellationToken)
    {
        var query = db.Cases.AsNoTracking();

        if (filter.Status is { } status)
        {
            query = query.Where(c => c.Status == status);
        }

        if (filter.AssignedToMe)
        {
            query = query.Where(c => c.AssignedTechnicianId == currentUserId);
        }

        if (CaseValidator.Clean(filter.TrackingCode) is { } code)
        {
            var normalized = code.ToUpperInvariant();
            query = query.Where(c => c.TrackingCode == normalized);
        }

        if (CaseValidator.Clean(filter.Query) is { } text)
        {
            var pattern = $"%{EscapeLike(text)}%";
            // Phones are stored as +994501234567; local input like "050 123 45 67" drops the trunk 0 to match.
            var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
            if (digits.StartsWith('0'))
            {
                digits = digits[1..];
            }

            var phonePattern = digits.Length >= 3 ? $"%{digits}%" : null;

            query = query.Where(c =>
                EF.Functions.ILike(c.CustomerName, pattern, "\\") ||
                EF.Functions.ILike(c.CustomerPhone, pattern, "\\") ||
                (phonePattern != null && EF.Functions.Like(c.CustomerPhone, phonePattern)) ||
                (c.CustomerEmail != null && EF.Functions.ILike(c.CustomerEmail, pattern, "\\")) ||
                EF.Functions.ILike(c.Device, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var today = Today;

        var items = await query
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .Skip((filter.Page - 1) * filter.PerPage)
            .Take(filter.PerPage)
            .Select(c => new CaseSummaryResponse(
                c.Id,
                c.TrackingCode,
                c.CaseType,
                c.Status,
                new CustomerResponse(c.CustomerName, c.CustomerPhone, c.CustomerEmail),
                c.DeviceCategory,
                c.Device,
                c.AssignedTechnician == null ? null : new PersonRef(c.AssignedTechnician.Id, c.AssignedTechnician.Name),
                c.CreatedAt,
                c.UpdatedAt,
                c.EstimatedCompletionDate,
                c.EstimatedCompletionDate < today && c.Status != CaseStatus.ReadyForPickup && c.Status != CaseStatus.Closed,
                c.Assessment != null && c.Assessment.Flagged && c.Review == null))
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<CaseResponse?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var repairCase = await LoadAsync(id, tracking: false, cancellationToken);
        return repairCase is null ? null : CaseMapper.ToResponse(repairCase, Today);
    }

    public async Task<CaseResult<CaseResponse>> CreateAsync(CaseRequest request, Guid currentUserId, CancellationToken cancellationToken)
    {
        var errors = CaseValidator.Validate(request);
        await ValidateTechnicianAsync(request.AssignedTechnicianId, errors, cancellationToken);
        if (errors.Count > 0)
        {
            return CaseResult<CaseResponse>.Invalid(errors);
        }

        var now = Now;
        var repairCase = new RepairCase
        {
            Id = Guid.CreateVersion7(now),
            TrackingCode = await NewTrackingCodeAsync(cancellationToken),
            CaseType = request.CaseType!.Value,
            Status = CaseStatus.Received,
            CustomerName = "",
            CustomerPhone = "",
            DeviceCategory = request.DeviceCategory!.Value,
            Device = "",
            IssueDescription = "",
            CreatedById = currentUserId,
            CreatedAt = now
        };
        Apply(repairCase, request);
        repairCase.StatusHistory.Add(new StatusChange
        {
            Status = CaseStatus.Received,
            ChangedById = currentUserId,
            ChangedAt = now
        });

        db.Cases.Add(repairCase);
        await db.SaveChangesAsync(cancellationToken);

        return CaseResult<CaseResponse>.Ok((await GetAsync(repairCase.Id, cancellationToken))!);
    }

    public async Task<CaseResult<CaseResponse>> UpdateAsync(Guid id, CaseRequest request, CancellationToken cancellationToken)
    {
        var repairCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (repairCase is null)
        {
            return CaseResult<CaseResponse>.NotFound();
        }

        if (repairCase.Status == CaseStatus.Closed)
        {
            return CaseResult<CaseResponse>.Conflict("A closed case cannot be edited.");
        }

        var errors = CaseValidator.Validate(request);
        await ValidateTechnicianAsync(request.AssignedTechnicianId, errors, cancellationToken);
        if (errors.Count > 0)
        {
            return CaseResult<CaseResponse>.Invalid(errors);
        }

        repairCase.CaseType = request.CaseType!.Value;
        repairCase.DeviceCategory = request.DeviceCategory!.Value;
        Apply(repairCase, request);
        repairCase.UpdatedAt = Now;
        await db.SaveChangesAsync(cancellationToken);

        return CaseResult<CaseResponse>.Ok((await GetAsync(id, cancellationToken))!);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Cases.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<CaseResult<CaseResponse>> ChangeStatusAsync(
        Guid id, ChangeStatusRequest request, Guid currentUserId, CancellationToken cancellationToken)
    {
        var repairCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (repairCase is null)
        {
            return CaseResult<CaseResponse>.NotFound();
        }

        var errors = CaseValidator.Validate(request);
        if (errors.Count > 0)
        {
            return CaseResult<CaseResponse>.Invalid(errors);
        }

        if (repairCase.Status == CaseStatus.Closed)
        {
            return CaseResult<CaseResponse>.Conflict("The case is closed; its status can no longer change.");
        }

        var status = request.Status!.Value;
        if (status == repairCase.Status)
        {
            return CaseResult<CaseResponse>.Invalid("status", $"The case is already {status}.");
        }

        var now = Now;
        repairCase.Status = status;
        repairCase.UpdatedAt = now;
        if (status == CaseStatus.ReadyForPickup)
        {
            repairCase.CompletedAt ??= now;
        }

        db.StatusChanges.Add(new StatusChange
        {
            CaseId = id,
            Status = status,
            Note = CaseValidator.Clean(request.Note),
            ChangedById = currentUserId,
            ChangedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);

        return CaseResult<CaseResponse>.Ok((await GetAsync(id, cancellationToken))!);
    }

    public async Task<CaseResult<CaseResponse>> CloseAsync(
        Guid id, CloseCaseRequest request, Guid currentUserId, CancellationToken cancellationToken)
    {
        var repairCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (repairCase is null)
        {
            return CaseResult<CaseResponse>.NotFound();
        }

        var errors = CaseValidator.Validate(request);
        var now = Now;
        if (request.CompletedAt is { } completedAt && (completedAt < repairCase.CreatedAt || completedAt > now.AddMinutes(5)))
        {
            errors.Add(new FieldError("completedAt", "completedAt must be between the case creation time and now."));
        }

        if (errors.Count > 0)
        {
            return CaseResult<CaseResponse>.Invalid(errors);
        }

        if (repairCase.Status == CaseStatus.Closed)
        {
            return CaseResult<CaseResponse>.Conflict("The case is already closed.");
        }

        repairCase.Status = CaseStatus.Closed;
        repairCase.Outcome = request.Outcome!.Value;
        repairCase.CompletedAt = request.CompletedAt ?? repairCase.CompletedAt ?? now;
        repairCase.ClosedAt = now;
        repairCase.UpdatedAt = now;

        db.StatusChanges.Add(new StatusChange
        {
            CaseId = id,
            Status = CaseStatus.Closed,
            Note = $"Outcome: {repairCase.Outcome}",
            ChangedById = currentUserId,
            ChangedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);

        return CaseResult<CaseResponse>.Ok((await GetAsync(id, cancellationToken))!);
    }

    public async Task<PublicTrackingResponse?> TrackAsync(string trackingCode, CancellationToken cancellationToken)
    {
        var code = trackingCode.Trim().ToUpperInvariant();
        var repairCase = await db.Cases.AsNoTracking()
            .Include(c => c.Assessment)
            .Include(c => c.Review)
            .Include(c => c.StatusHistory)
            .AsSplitQuery()
            .SingleOrDefaultAsync(c => c.TrackingCode == code, cancellationToken);

        return repairCase is null ? null : CaseMapper.ToPublic(repairCase);
    }

    private Task<RepairCase?> LoadAsync(Guid id, bool tracking, CancellationToken cancellationToken)
    {
        var query = db.Cases
            .Include(c => c.AssignedTechnician)
            .Include(c => c.CreatedBy)
            .Include(c => c.Assessment).ThenInclude(a => a!.AssessedBy)
            .Include(c => c.AiPrediction)
            .Include(c => c.Review).ThenInclude(r => r!.ReviewedBy)
            .Include(c => c.StatusHistory).ThenInclude(s => s.ChangedBy)
            .AsSplitQuery();

        return (tracking ? query : query.AsNoTracking()).SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    private static void Apply(RepairCase repairCase, CaseRequest request)
    {
        repairCase.CustomerName = request.Customer!.Name!.Trim();
        repairCase.CustomerPhone = CaseValidator.NormalizePhone(request.Customer.Phone!);
        repairCase.CustomerEmail = CaseValidator.Clean(request.Customer.Email)?.ToLowerInvariant();
        repairCase.Device = request.Device!.Trim();
        repairCase.IssueDescription = request.IssueDescription!.Trim();
        repairCase.AssignedTechnicianId = request.AssignedTechnicianId;
    }

    private async Task ValidateTechnicianAsync(Guid? technicianId, List<FieldError> errors, CancellationToken cancellationToken)
    {
        if (technicianId is { } id &&
            !await db.Users.AnyAsync(u => u.Id == id && u.Role == UserRole.Technician, cancellationToken))
        {
            errors.Add(new FieldError("assignedTechnicianId", "assignedTechnicianId must be the id of a technician."));
        }
    }

    private async Task<string> NewTrackingCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < TrackingCodeAttempts; attempt++)
        {
            var code = "FT-" + RandomNumberGenerator.GetString(TrackingAlphabet, 4);
            if (!await db.Cases.AnyAsync(c => c.TrackingCode == code, cancellationToken))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Could not find a free tracking code.");
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
