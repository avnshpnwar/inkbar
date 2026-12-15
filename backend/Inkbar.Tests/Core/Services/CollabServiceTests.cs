namespace Inkbar.Tests.Core.Services;

public sealed class CollabServiceTests : IDisposable
{
    private readonly FakeTimeProvider timeProvider = new(T0);

    private readonly InMemoryBoardRepository repository = new();

    private readonly RecordingBroadcaster broadcaster = new();

    private readonly BoardRegistry registry;

    private readonly CollabService collab;

    private readonly BoardBroadcastService broadcast;

    public CollabServiceTests()
    {
        var collabOptions = Options.Create(new CollabOptions { MaxElementBytes = 200, MaxPresenceBytes = 10 });

        registry = new BoardRegistry(
            NullLogger<BoardRegistry>.Instance,
            repository,
            collabOptions,
            Options.Create(new ResidencyOptions()),
            timeProvider);

        collab = new CollabService(
            NullLogger<CollabService>.Instance,
            repository,
            registry,
            broadcaster,
            collabOptions,
            new BoardMetrics(new RecordingMeterFactory(), registry),
            timeProvider);

        broadcast = new BoardBroadcastService(
            NullLogger<BoardBroadcastService>.Instance,
            registry,
            broadcaster,
            new BoardMetrics(new RecordingMeterFactory(), registry),
            timeProvider);
    }

    public void Dispose() => registry.Dispose();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("123456789012345678901234567890123456789012345678901")]
    public async Task NameMustHave1To50CharactersAsync(string? name)
    {
        var boardId = repository.AddBoard();

        var outcome = await collab.JoinAsync(boardId, "c1", name, null, null, CancellationToken.None);

        Assert.IsType<InvalidMemberName>(outcome.Value);

        Assert.Empty(registry.GetSessions());
    }

    [Fact]
    public async Task JoinAddsTheConnectionFirstAndAnnouncesTheMemberAsync()
    {
        var boardId = repository.AddBoard(Element("a", 1, 1));

        var joined = await JoinAsync(boardId, "c1", " Ann ");

        Assert.Equal(["connection:c1", "joined:Ann"], broadcaster.Events);

        Assert.IsType<FullLoadRequired>(joined.Changes.Value);

        Assert.Equal(["Ann"], joined.Members.Select(m => m.Name));
    }

    [Fact]
    public async Task NewcomerGetsEveryonesLatestPresenceAsync()
    {
        var boardId = repository.AddBoard();

        var ann = await JoinAsync(boardId, "c1", "Ann");

        collab.UpdatePresence(ann.Connection, [7]);

        broadcast.BroadcastPresence();

        await JoinAsync(boardId, "c2", "Bob");

        Assert.Contains("presence:c2", broadcaster.Events);

        Assert.Equal([7], Assert.Single(broadcaster.CurrentPresence).Payload);
    }

    [Fact]
    public async Task RejoinKeepsTheUserAndReturnsOnlyChangesAsync()
    {
        var boardId = repository.AddBoard(Element("stored", 1, 1));

        var connection = (await JoinAsync(boardId, "c1", "Ann")).Connection;

        Push(connection, """{"id":"a","version":1,"versionNonce":1}""");

        broadcast.BroadcastElements();

        broadcaster.Events.Clear();

        var again = CollabService.Rejoin(connection, connection.Session.Epoch, 0);

        Assert.Equal(connection.Member.UserId, again.Connection.Member.UserId);

        Assert.Single(again.Members);

        Assert.Empty(broadcaster.Events);

        var delta = Assert.IsType<ElementDelta>(again.Changes.Value);

        Assert.Equal("a", Assert.Single(delta.Elements).ElementId);
    }

    [Fact]
    public async Task LeavingTwiceIsAnnouncedOnceAsync()
    {
        var joined = await JoinAsync(repository.AddBoard(), "c1", "Ann");

        collab.Leave(joined.Connection);

        collab.Leave(joined.Connection);

        Assert.Single(broadcaster.Events, e => e.StartsWith("left:", StringComparison.Ordinal));

        Assert.Equal(0, joined.Connection.Session.MemberCount);
    }

    [Fact]
    public async Task InvalidElementsAreSkippedAndTheRestIsAppliedAsync()
    {
        var joined = await JoinAsync(repository.AddBoard(), "c1", "Ann");

        var result = Push(
            joined.Connection,
            """{"version":1,"versionNonce":1}""",
            """{"id":"ok","version":1,"versionNonce":1}""",
            $$"""{"id":"big","version":1,"versionNonce":1,"x":"{{new string('x', 200)}}"}""",
            "[]");

        Assert.Equal(new ApplyResult(1, 3, ElementRejection.InvalidId, 1), result);

        Assert.Equal(1, joined.Connection.Session.ElementCount);
    }

    [Fact]
    public async Task OversizedPayloadsAreRefusedAsync()
    {
        var joined = await JoinAsync(repository.AddBoard(), "c1", "Ann");

        Assert.True(collab.UpdatePresence(joined.Connection, new byte[10]));

        Assert.False(collab.UpdatePresence(joined.Connection, new byte[11]));

        Assert.False(CollabService.UpdateViewport(joined.Connection, new byte[1025]));

        Assert.False(collab.Summon(joined.Connection, new byte[1025]));

        Assert.Equal(
            PresentingStart.ViewportTooLarge,
            CollabService.StartPresenting(joined.Connection, new byte[1025]));

        Assert.Null(joined.Connection.Session.GetPresentation());

        Assert.True(collab.Summon(joined.Connection, new byte[1024]));

        Assert.Single(broadcaster.Events, "summoned:Ann");
    }

    [Fact]
    public async Task JoinRecordsActivityOlderThanAnHourAsync()
    {
        var boardId = repository.AddBoard();

        timeProvider.Advance(TimeSpan.FromMinutes(59));

        await JoinAsync(boardId, "c1", "Ann");

        Assert.Equal(T0, (await repository.GetBoardAsync(boardId, CancellationToken.None))!.LastActivityAt);

        timeProvider.Advance(TimeSpan.FromMinutes(2));

        await JoinAsync(boardId, "c2", "Bob");

        Assert.Equal(
            T0.AddMinutes(61),
            (await repository.GetBoardAsync(boardId, CancellationToken.None))!.LastActivityAt);
    }

    [Fact]
    public async Task JoinSkipsTheWriteWhileTheStoredActivityIsRecentAsync()
    {
        var boardId = repository.AddBoard();

        await JoinAsync(boardId, "c1", "Ann");

        Assert.Equal(0, repository.TouchCount);
    }

    [Fact]
    public async Task FailedWriteDoesNotLoseTheActivityOfASimultaneousJoinAsync()
    {
        var boardId = repository.AddBoard();

        timeProvider.Advance(TimeSpan.FromHours(2));

        repository.TouchGate = new TaskCompletionSource();

        repository.FailingTouches = 1;

        var first = JoinAsync(boardId, "c1", "Ann");

        var second = JoinAsync(boardId, "c2", "Bob");

        repository.TouchGate.SetResult();

        await Task.WhenAll(first, second);

        Assert.Equal(
            T0.AddHours(2),
            (await repository.GetBoardAsync(boardId, CancellationToken.None))!.LastActivityAt);

        await JoinAsync(boardId, "c3", "Cleo");

        Assert.Equal(2, repository.TouchCount);

        timeProvider.Advance(TimeSpan.FromMinutes(61));

        await JoinAsync(boardId, "c4", "Dan");

        Assert.Equal(3, repository.TouchCount);
    }

    [Fact]
    public async Task JoinAfterASaveSkipsTheWriteAsync()
    {
        var joined = await JoinAsync(repository.AddBoard(), "c1", "Ann");

        timeProvider.Advance(TimeSpan.FromHours(2));

        Push(joined.Connection, """{"id":"a","version":1,"versionNonce":1}""");

        var session = joined.Connection.Session;

        session.MarkSaved(session.TakeUnsaved()!);

        await JoinAsync(session.BoardId, "c2", "Bob");

        Assert.Equal(0, repository.TouchCount);
    }

    [Fact]
    public async Task TickCombinesChangesIntoOneFrameAndIdleTicksSendNothingAsync()
    {
        var joined = await JoinAsync(repository.AddBoard(), "c1", "Ann");

        Push(joined.Connection, """{"id":"a","version":1,"versionNonce":1}""");

        Push(joined.Connection, """{"id":"b","version":1,"versionNonce":1}""");

        broadcast.BroadcastElements();

        broadcast.BroadcastElements();

        Assert.Equal(2, Assert.Single(broadcaster.ElementFrames).Elements.Count);

        broadcast.BroadcastPresence();

        Assert.Empty(broadcaster.PresenceFrames);
    }

    [Fact]
    public async Task SavedPositionIsAnnouncedOnceAfterItsFrameAsync()
    {
        var boardId = repository.AddBoard();

        var outcome = await collab.JoinAsync(boardId, "c1", "Ann", null, null, CancellationToken.None);

        var session = Assert.IsType<Joined>(outcome.Value).Connection.Session;

        session.ApplyElements([Element("a", 1, 1)]);

        broadcast.BroadcastElements();

        Assert.Empty(broadcaster.SavedSeqs);

        session.MarkSaved(session.TakeUnsaved()!);

        broadcast.BroadcastElements();

        broadcast.BroadcastElements();

        Assert.Equal([1], broadcaster.SavedSeqs);
    }

    [Fact]
    public async Task SlowBoardIsPausedWithoutLosingChangesOrDelayingOthersAsync()
    {
        var slow = (await JoinAsync(repository.AddBoard(), "c1", "Ann")).Connection;

        var other = (await JoinAsync(repository.AddBoard(), "c2", "Bob")).Connection;

        for (var i = 0; i < BoardBroadcastService.MAX_PENDING_SENDS; i++)
        {
            slow.Session.BeginSend();
        }

        Push(slow, """{"id":"a","version":1,"versionNonce":1}""");

        Push(other, """{"id":"b","version":1,"versionNonce":1}""");

        broadcast.BroadcastElements();

        Assert.Equal(other.Session.Epoch, Assert.Single(broadcaster.ElementFrames).Epoch);

        slow.Session.EndSend();

        broadcast.BroadcastElements();

        var resumed = broadcaster.ElementFrames[1];

        Assert.Equal((slow.Session.Epoch, 1L), (resumed.Epoch, resumed.Seq));
    }

    [Fact]
    public async Task UnfinishedSendDoesNotBlockTheNextTickAsync()
    {
        var connection = (await JoinAsync(repository.AddBoard(), "c1", "Ann")).Connection;

        broadcaster.SendGate = new TaskCompletionSource();

        Push(connection, """{"id":"a","version":1,"versionNonce":1}""");

        broadcast.BroadcastElements();

        Push(connection, """{"id":"a","version":2,"versionNonce":1}""");

        broadcast.BroadcastElements();

        Assert.Equal([1L, 2L], broadcaster.ElementFrames.Select(f => f.Seq));

        Assert.Equal(2, connection.Session.PendingSends);
    }

    private async Task<Joined> JoinAsync(Guid boardId, string connectionId, string name)
    {
        var outcome = await collab.JoinAsync(boardId, connectionId, name, null, null, CancellationToken.None);

        return Assert.IsType<Joined>(outcome.Value);
    }

    private ApplyResult Push(BoardConnection connection, params string[] elements)
    {
        return collab.PushElements(connection, elements.Select(Encoding.UTF8.GetBytes));
    }
}
