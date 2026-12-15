using FixTrack.Domain.Users;

namespace FixTrack.Domain.Cases;

/// <summary>
/// A photo or document attached to a case as evidence, for example the device's condition at intake,
/// a damaged part or a warranty receipt. The file content is stored in the database with the case.
/// </summary>
public sealed class CaseEvidence
{
    public Guid Id { get; init; }

    public Guid CaseId { get; init; }

    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public long SizeBytes { get; init; }

    public required byte[] Data { get; init; }

    public string? Note { get; init; }

    public Guid UploadedById { get; init; }

    public User UploadedBy { get; init; } = null!;

    public DateTimeOffset UploadedAt { get; init; }
}
