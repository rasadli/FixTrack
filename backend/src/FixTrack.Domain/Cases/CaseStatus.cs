namespace FixTrack.Domain.Cases;

public enum CaseStatus
{
    Received,
    Diagnosing,
    AwaitingParts,
    InRepair,
    ReadyForPickup,
    Closed
}
