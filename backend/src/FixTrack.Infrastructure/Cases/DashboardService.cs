using FixTrack.Application.Dashboard;
using FixTrack.Domain.Cases;
using FixTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FixTrack.Infrastructure.Cases;

public sealed class DashboardService(FixTrackDbContext db, TimeProvider timeProvider) : IDashboardService
{
    public const int ListLimit = 20;
    public const int RecentLimit = 10;

    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var cases = db.Cases.AsNoTracking();

        // One DbContext cannot run queries in parallel, so these run one after another; each is a single indexed query.
        var byStatus = await cases.GroupBy(c => c.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Status, row => row.Count, cancellationToken);

        var overdueCount = await cases.CountAsync(CaseQueries.Overdue(today), cancellationToken);
        var needsReviewCount = await cases.CountAsync(CaseQueries.NeedsReview, cancellationToken);

        // Most overdue first.
        var overdue = await cases.Where(CaseQueries.Overdue(today))
            .OrderBy(c => c.EstimatedCompletionDate).ThenBy(c => c.CreatedAt)
            .Take(ListLimit)
            .Select(CaseQueries.Summary(today))
            .ToListAsync(cancellationToken);

        // Waiting longest first.
        var needsReview = await cases.Where(CaseQueries.NeedsReview)
            .OrderBy(c => c.Assessment!.AssessedAt)
            .Take(ListLimit)
            .Select(CaseQueries.Summary(today))
            .ToListAsync(cancellationToken);

        // Most recently created or changed.
        var recent = await cases
            .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt).ThenByDescending(c => c.CreatedAt)
            .Take(RecentLimit)
            .Select(CaseQueries.Summary(today))
            .ToListAsync(cancellationToken);

        var allStatuses = Enum.GetValues<CaseStatus>().ToDictionary(status => status, status => byStatus.GetValueOrDefault(status));
        var open = allStatuses.Where(pair => pair.Key != CaseStatus.Closed).Sum(pair => pair.Value);

        return new DashboardResponse(new DashboardCounts(open, overdueCount, needsReviewCount, allStatuses), overdue, needsReview, recent);
    }
}
