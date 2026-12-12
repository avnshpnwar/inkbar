namespace ExCollab.Core.Models;

public sealed record BoardFull(Guid BoardId);

public readonly union JoinBoardOutcome(BoardSession, BoardNotFound, ServerBusy, BoardFull);
