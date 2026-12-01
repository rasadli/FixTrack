using FixTrack.Application.Cases.Contracts;

namespace FixTrack.Application.Cases;

public interface IAssessmentService
{
    // PUT /cases/{id}/assessment: saves the technician's estimate, asks the AI service for a range and flags it if outside.
    Task<CaseResult<CaseChange>> SaveAssessmentAsync(Guid caseId, AssessmentRequest request, Guid currentUserId, CancellationToken cancellationToken);

    // POST /cases/{id}/review: a manager approves or rejects a flagged estimate.
    Task<CaseResult<CaseChange>> ReviewAsync(Guid caseId, ReviewRequest request, Guid currentUserId, CancellationToken cancellationToken);
}
