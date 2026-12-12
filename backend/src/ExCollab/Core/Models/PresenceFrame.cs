namespace ExCollab.Core.Models;

// an opaque presence or viewport payload of one member
public sealed record MemberPayload(string UserId, byte[] Payload);

// a leader's viewport and the connections that follow it
public sealed record ViewportUpdate(MemberPayload Viewport, IReadOnlyList<string> FollowerConnectionIds);

// a leader's connection and everyone who follows it now
public sealed record FollowersUpdate(string ConnectionId, IReadOnlyList<string> FollowerUserIds);

// everything one presence tick sends for a board
public sealed record PresenceFrame(
    IReadOnlyList<MemberPayload> Users,
    IReadOnlyList<ViewportUpdate> Viewports,
    IReadOnlyList<FollowersUpdate> Followers);
