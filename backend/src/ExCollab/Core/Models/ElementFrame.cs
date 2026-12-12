namespace ExCollab.Core.Models;

// one broadcast of a board's changed elements; seq values of consecutive
// frames differ by exactly one
public sealed record ElementFrame(
    Guid Epoch,
    long Seq,
    IReadOnlyList<ElementEntry> Elements);
