namespace ExCollab.Core.Models;

// the elements changed after the client's last seq, tombstones included
public sealed record ElementDelta(
    Guid Epoch,
    long Seq,
    IReadOnlyList<ElementEntry> Elements);

// the client's epoch or seq doesn't match this board in memory: it loads the
// whole scene over HTTP
public sealed record FullLoadRequired(Guid Epoch, long Seq);

public readonly union DeltaOutcome(ElementDelta, FullLoadRequired);
