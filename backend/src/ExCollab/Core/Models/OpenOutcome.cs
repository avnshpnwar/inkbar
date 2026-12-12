namespace ExCollab.Core.Models;

public sealed record BoardNotFound(Guid BoardId);

// loading the board would exceed Residency:MaxResidentBytes and no idle board
// could be evicted to make room
public sealed record ServerBusy(Guid BoardId);

public readonly union OpenOutcome(BoardSession, BoardNotFound, ServerBusy);
