namespace ExCollab.Core.Models;

public sealed record SnapshotSummary(
    Guid Id,
    DateTimeOffset TakenAt,
    int ElementCount);
