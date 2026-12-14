using FixTrack.Application.Cases.Contracts;

namespace FixTrack.Application.Cases;

public interface IAssessmentService
{
    Task<CaseResult<CaseChange>> SaveAssessmentAsync(Guid caseId, AssessmentRequest request, Guid currentUserId, CancellationToken cancellationToken);

    Task<CaseResult<CaseChange>> ReviewAsync(Guid caseId, ReviewRequest request, Guid currentUserId, CancellationToken cancellationToken);
}
