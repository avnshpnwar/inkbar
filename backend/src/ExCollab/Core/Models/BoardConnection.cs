namespace ExCollab.Core.Models;

// one joined connection: a member keeps its board in memory until it leaves
public sealed record BoardConnection(BoardSession Session, BoardMember Member);
