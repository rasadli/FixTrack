using System.Linq.Expressions;
using FixTrack.Application.Cases.Contracts;
using FixTrack.Domain.Cases;

namespace FixTrack.Infrastructure.Cases;

// The overdue and needs-review rules as SQL-translatable expressions, shared by the case list and the dashboard.
// They match RepairCase.IsOverdue and RepairCase.NeedsReview in the domain.
internal static class CaseQueries
{
    public static Expression<Func<RepairCase, bool>> Overdue(DateOnly today) =>
        c => c.EstimatedCompletionDate < today && c.Status != CaseStatus.ReadyForPickup && c.Status != CaseStatus.Closed;

    public static readonly Expression<Func<RepairCase, bool>> NeedsReview =
        c => c.Assessment != null && c.Assessment.Flagged && c.Review == null && c.Status != CaseStatus.Closed;

    public static readonly Expression<Func<RepairCase, bool>> Open = c => c.Status != CaseStatus.Closed;

    // EF cannot call the expressions above inside a projection, so the two rules are repeated here.
    public static Expression<Func<RepairCase, CaseSummaryResponse>> Summary(DateOnly today) => c => new CaseSummaryResponse(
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
        c.Assessment != null && c.Assessment.Flagged && c.Review == null && c.Status != CaseStatus.Closed);
}
