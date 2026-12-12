namespace ExCollab.Core.Models;

// Members includes the one who joined
public sealed record Joined(
    BoardConnection Connection,
    DeltaOutcome Changes,
    IReadOnlyList<BoardMember> Members);

public sealed record InvalidMemberName;

public readonly union JoinOutcome(Joined, InvalidMemberName, BoardNotFound, ServerBusy, BoardFull);
