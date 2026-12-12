namespace ExCollab.Core.Models;

// the unsaved elements taken for one save; every change made after TakenAt
// stays unsaved until a later save
public sealed record SaveBatch(
    IReadOnlyList<ElementEntry> Elements,
    DateTimeOffset TakenAt);
