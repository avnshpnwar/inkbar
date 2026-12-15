namespace Inkbar.Tests.Core.Models;

public sealed class BoardSessionMemberTests
{
    private readonly BoardSession session = new(
        Guid.CreateVersion7(),
        [],
        T0,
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

        Assert.Equal(["c-u2"], update.ViewerConnectionIds);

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

    [Fact]
    public void PresentersViewportGoesToEveryoneElse()
    {
        Assert.True(session.TryStartPresenting("u1", [1]));

        Assert.Equal([1], session.TakePresenceFrame()!.Presenting!.Presentation!.Payload);

        session.UpdateViewport("u1", [2]);

        var frame = session.TakePresenceFrame()!;

        Assert.Null(frame.Presenting);

        var viewport = Assert.Single(frame.Viewports);

        Assert.Equal(["c-u2", "c-u3"], viewport.ViewerConnectionIds.Order(StringComparer.Ordinal));

        // for a member who joins later
        Assert.Equal([2], session.GetPresentation()!.Payload);
    }

    [Fact]
    public void OnlyOneMemberPresentsAtATime()
    {
        Assert.False(session.TryStartPresenting("other-board", [1]));

        Assert.True(session.TryStartPresenting("u1", [1]));

        Assert.False(session.TryStartPresenting("u2", [2]));

        Assert.Equal("u1", session.GetPresentation()!.UserId);

        session.StopPresenting("u1");

        Assert.True(session.TryStartPresenting("u2", [2]));
    }

    [Fact]
    public void LateStopDoesNotEndTheNextPresentation()
    {
        session.TryStartPresenting("u1", [1]);

        session.StopPresenting("u1");

        session.TryStartPresenting("u2", [2]);

        session.TakePresenceFrame();

        session.StopPresenting("u1");

        Assert.Null(session.TakePresenceFrame());

        Assert.Equal("u2", session.GetPresentation()!.UserId);
    }

    [Fact]
    public void PresentationEndsWhenThePresenterLeaves()
    {
        session.TryStartPresenting("u1", [1]);

        session.TakePresenceFrame();

        session.RemoveMember("u2");

        Assert.NotNull(session.GetPresentation());

        session.RemoveMember("u1");

        var presenting = session.TakePresenceFrame()!.Presenting;

        Assert.NotNull(presenting);

        Assert.Null(presenting.Presentation);
    }

    [Fact]
    public void ViewportStopsWithThePresentationButStillReachesFollowers()
    {
        session.TryFollow("u2", "u1");

        session.TryStartPresenting("u1", [1]);

        session.UpdateViewport("u1", [2]);

        session.StopPresenting("u1");

        Assert.Equal(["c-u2"], Assert.Single(session.TakePresenceFrame()!.Viewports).ViewerConnectionIds);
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
