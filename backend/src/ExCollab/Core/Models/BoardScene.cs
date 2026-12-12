namespace ExCollab.Core.Models;

// every element of a board, tombstones included, as of the given seq
public sealed record BoardScene(
    Guid Epoch,
    long Seq,
    IReadOnlyList<ElementEntry> Elements);
