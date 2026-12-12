namespace ExCollab.Tests.Core.Models;

public sealed class BoardSessionMemberTests
{
    private readonly BoardSession session = new(
        Guid.CreateVersion7(),
        [],
        new CollabOptions(),
        new FakeTimeProvider(T0));

    public BoardSessionMemberTests()
    {
        foreach (var userId in new[] { "u1", "u2", "u3" })
        {
            Assert.Equal(MemberAdmission.Added, session.TryAddMember(Member(userId)));
        }
    }

    [Fact]
    public void PresenceTickSendsOnlyTheLatestOfChangedMembers()
    {
        session.UpdatePresence("u1", [1]);

        session.UpdatePresence("u1", [2]);

        var user = Assert.Single(session.TakePresenceFrame()!.Users);

        Assert.Equal("u1", user.UserId);

        Assert.Equal([2], user.Payload);

        Assert.Null(session.TakePresenceFrame());

        // still known, for a member who joins later
        Assert.Equal([2], Assert.Single(session.GetPresence()).Payload);
    }

    [Fact]
    public void ViewportGoesOnlyToFollowers()
    {
        session.UpdateViewport("u1", [1]);

        Assert.Null(session.TakePresenceFrame());

        Assert.True(session.TryFollow("u2", "u1"));

        session.UpdateViewport("u1", [2]);

        session.UpdateViewport("u1", [3]);

        var frame = session.TakePresenceFrame()!;

        var update = Assert.Single(frame.Viewports);

        Assert.Equal([3], update.Viewport.Payload);

        Assert.Equal(["c-u2"], update.FollowerConnectionIds);

        AssertFollowers(frame, ("c-u1", ["u2"]));
    }

    [Fact]
    public void FollowingOneselfOrAStrangerIsRejected()
    {
        Assert.False(session.TryFollow("u1", "u1"));

        Assert.False(session.TryFollow("u1", "other-board"));

        Assert.False(session.TryFollow("gone", "u1"));

        Assert.Null(session.TakePresenceFrame());
    }

    [Fact]
    public void FollowingSomeoneElseUpdatesBothLeaders()
    {
        session.TryFollow("u3", "u1");

        session.TakePresenceFrame();

        session.TryFollow("u3", "u2");

        AssertFollowers(session.TakePresenceFrame()!, ("c-u1", []), ("c-u2", ["u3"]));

        // following the same leader again changes nothing
        session.TryFollow("u3", "u2");

        Assert.Null(session.TakePresenceFrame());

        session.Unfollow("u3");

        AssertFollowers(session.TakePresenceFrame()!, ("c-u2", []));
    }

    [Fact]
    public void LeaderWhoLeavesLosesItsFollowers()
    {
        session.TryFollow("u2", "u1");

        session.TakePresenceFrame();

        Assert.True(session.RemoveMember("u1"));

        Assert.False(session.RemoveMember("u1"));

        session.TryAddMember(Member("u1"));

        session.UpdateViewport("u1", [1]);

        Assert.Null(session.TakePresenceFrame());
    }

    [Fact]
    public void LeaderIsToldWhenAFollowerLeaves()
    {
        session.TryFollow("u2", "u1");

        session.TakePresenceFrame();

        session.RemoveMember("u2");

        AssertFollowers(session.TakePresenceFrame()!, ("c-u1", []));
    }

    private static void AssertFollowers(
        PresenceFrame frame,
        params (string ConnectionId, string[] UserIds)[] expected)
    {
        Assert.Equal(expected.Length, frame.Followers.Count);

        foreach (var (connectionId, userIds) in expected)
        {
            var update = Assert.Single(frame.Followers, f => f.ConnectionId == connectionId);

            Assert.Equal(userIds, update.FollowerUserIds);
        }
    }
}
