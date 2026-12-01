using FixTrack.Application.Cases.Contracts;
using FixTrack.Domain.Cases;

namespace FixTrack.Application.Dashboard;

// GET /api/v1/dashboard (FR-08). byStatus is an addition to the contract, for a status chart.
public sealed record DashboardCounts(int Open, int Overdue, int NeedsReview, IReadOnlyDictionary<CaseStatus, int> ByStatus);

public sealed record DashboardResponse(
    DashboardCounts Counts,
    IReadOnlyList<CaseSummaryResponse> Overdue,
    IReadOnlyList<CaseSummaryResponse> NeedsReview,
    IReadOnlyList<CaseSummaryResponse> Recent);

public interface IDashboardService
{
    Task<DashboardResponse> GetAsync(CancellationToken cancellationToken);
}
