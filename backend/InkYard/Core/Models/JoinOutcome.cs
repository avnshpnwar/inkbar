namespace InkYard.Core.Models;

// Members includes the one who joined; Presentation is null when nobody presents
public sealed record Joined(
    BoardConnection Connection,
    DeltaOutcome Changes,
    IReadOnlyList<BoardMember> Members,
    MemberPayload? Presentation);

public sealed record InvalidMemberName;

public readonly union JoinOutcome(Joined, InvalidMemberName, BoardNotFound, ServerBusy, BoardFull);
