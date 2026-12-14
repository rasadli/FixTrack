using FixTrack.Application.Cases.Contracts;
using FixTrack.Domain.Cases;

namespace FixTrack.Application.Dashboard;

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
