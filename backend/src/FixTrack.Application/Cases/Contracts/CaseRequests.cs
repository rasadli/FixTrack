using FixTrack.Domain.Cases;

namespace FixTrack.Application.Cases.Contracts;

// All fields are nullable so a missing value is reported as "x is required." instead of a JSON binding error.

public sealed record CustomerRequest(string? Name, string? Phone, string? Email);

// Body of POST /cases and PUT /cases/{id}. PUT replaces these fields; status changes go through /status and /close.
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
