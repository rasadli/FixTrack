using FixTrack.Application.Cases.Contracts;

namespace FixTrack.Application.Cases;

public interface ICaseService
{
    Task<(IReadOnlyList<CaseSummaryResponse> Items, int Total)> ListAsync(CaseFilter filter, Guid currentUserId, CancellationToken cancellationToken);

    Task<CaseResponse?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<CaseResult<CaseResponse>> CreateAsync(CaseRequest request, Guid currentUserId, CancellationToken cancellationToken);

    Task<CaseResult<CaseResponse>> UpdateAsync(Guid id, CaseRequest request, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<CaseResult<CaseResponse>> ChangeStatusAsync(Guid id, ChangeStatusRequest request, Guid currentUserId, CancellationToken cancellationToken);

    Task<CaseResult<CaseResponse>> CloseAsync(Guid id, CloseCaseRequest request, Guid currentUserId, CancellationToken cancellationToken);

    Task<PublicTrackingResponse?> TrackAsync(string trackingCode, CancellationToken cancellationToken);
}
