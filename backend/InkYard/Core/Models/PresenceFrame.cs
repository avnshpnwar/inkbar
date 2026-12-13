namespace InkYard.Core.Models;

// an opaque presence or viewport payload of one member
public sealed record MemberPayload(string UserId, byte[] Payload);

// a member's viewport and the connections that get it: its followers, or everyone
// else while the member presents
public sealed record ViewportUpdate(MemberPayload Viewport, IReadOnlyList<string> ViewerConnectionIds);

// a leader's connection and everyone who follows it now
public sealed record FollowersUpdate(string ConnectionId, IReadOnlyList<string> FollowerUserIds);

// the presenter and their viewport, or null when the presentation ended
public sealed record PresentingUpdate(MemberPayload? Presentation);

// everything one presence tick sends for a board; Presenting is null when
// nobody started or stopped
public sealed record PresenceFrame(
    IReadOnlyList<MemberPayload> Users,
    IReadOnlyList<ViewportUpdate> Viewports,
    IReadOnlyList<FollowersUpdate> Followers,
    PresentingUpdate? Presenting);
