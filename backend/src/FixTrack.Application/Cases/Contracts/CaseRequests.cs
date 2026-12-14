using FixTrack.Domain.Cases;

namespace FixTrack.Application.Cases.Contracts;


public sealed record CustomerRequest(string? Name, string? Phone, string? Email);

public sealed record CaseRequest(
    CaseType? CaseType,
    CustomerRequest? Customer,
    DeviceCategory? DeviceCategory,
    string? Device,
    string? IssueDescription,
    Guid? AssignedTechnicianId);

public sealed record ChangeStatusRequest(CaseStatus? Status, string? Note);

public sealed record CloseCaseRequest(CaseOutcome? Outcome, DateTimeOffset? CompletedAt);

public sealed record CaseFilter(
    CaseStatus? Status,
    string? Query,
    string? TrackingCode,
    bool AssignedToMe,
    int Page,
    int PerPage);
