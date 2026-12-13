namespace InkYard.Tests.Core.Services;

public sealed class BoardMetricsTests : IDisposable
{
    private readonly FakeTimeProvider timeProvider = new(T0);

    private readonly InMemoryBoardRepository repository = new();

    private readonly RecordingBroadcaster broadcaster = new();

    private readonly RecordingMeterFactory meterFactory = new();

    private readonly BoardRegistry registry;

    private readonly CollabService collab;

    private readonly BoardBroadcastService broadcast;

    private readonly BoardPersistenceService persistence;

    public BoardMetricsTests()
    {
        var collabOptions = Options.Create(new CollabOptions { MaxMembersPerBoard = 2 });

        registry = new BoardRegistry(
            NullLogger<BoardRegistry>.Instance,
            repository,
            collabOptions,
            Options.Create(new ResidencyOptions()),
            timeProvider);

        BoardMetrics boardMetrics = new(meterFactory, registry);

        collab = new CollabService(
            NullLogger<CollabService>.Instance,
            repository,
            registry,
            broadcaster,
            collabOptions,
            boardMetrics,
            timeProvider);

        broadcast = new BoardBroadcastService(
            NullLogger<BoardBroadcastService>.Instance,
            registry,
            broadcaster,
            boardMetrics,
            timeProvider);

        persistence = new BoardPersistenceService(
            NullLogger<BoardPersistenceService>.Instance,
            repository,
            registry,
            Options.Create(new PersistenceOptions()),
            boardMetrics,
            timeProvider);
    }

    public void Dispose()
    {
        meterFactory.Dispose();

        registry.Dispose();
    }

    [Fact]
    public async Task ShowsBoardsAndPeopleInMemoryAsync()
    {
        var firstBoardId = repository.AddBoard(Element("a", 1, 1));

        var secondBoardId = repository.AddBoard();

        await JoinAsync(firstBoardId, "c1", "Ann");

        await JoinAsync(firstBoardId, "c2", "Bob");

        await JoinAsync(secondBoardId, "c3", "Kim");

        Assert.Equal(2, meterFactory.Read("inkyard.boards"));

        Assert.Equal(3, meterFactory.Read("inkyard.members"));

        Assert.True(meterFactory.Read("inkyard.boards.memory") > 0);
    }

    [Fact]
    public async Task CountsJoinsRefusedBecauseTheBoardIsFullAsync()
    {
        var boardId = repository.AddBoard();

        await JoinAsync(boardId, "c1", "Ann");

        await JoinAsync(boardId, "c2", "Bob");

        var outcome = await collab.JoinAsync(boardId, "c3", "Kim", null, null, CancellationToken.None);

        Assert.IsType<BoardFull>(outcome.Value);

        Assert.Equal(1, meterFactory.Read("inkyard.joins.refused", BoardMetrics.BOARD_FULL));
    }

    [Fact]
    public async Task CountsFramesAndTicksAsync()
    {
        var boardId = repository.AddBoard();

        var joined = await JoinAsync(boardId, "c1", "Ann");

        collab.PushElements(joined.Connection, [Encoding.UTF8.GetBytes("""{"id":"a","version":1,"versionNonce":1}""")]);

        broadcast.BroadcastElements();

        broadcast.BroadcastElements();

        Assert.Equal(1, meterFactory.Read("inkyard.frames.sent", BoardMetrics.ELEMENTS));

        Assert.Equal(2, meterFactory.Count("inkyard.tick.duration", BoardMetrics.ELEMENTS));
    }

    [Fact]
    public async Task CountsFailedSavesAndTimesTheOthersAsync()
    {
        var boardId = repository.AddBoard();

        var joined = await JoinAsync(boardId, "c1", "Ann");

        collab.PushElements(joined.Connection, [Encoding.UTF8.GetBytes("""{"id":"a","version":1,"versionNonce":1}""")]);

        repository.FailingSaves = 1;

        timeProvider.Advance(TimeSpan.FromSeconds(10));

        await persistence.RunOnceAsync(CancellationToken.None);

        // the retry comes 1 s later
        timeProvider.Advance(TimeSpan.FromSeconds(1));

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, meterFactory.Read("inkyard.save.failures"));

        Assert.Equal(1, meterFactory.Count("inkyard.save.duration"));
    }

    private async Task<Joined> JoinAsync(Guid boardId, string connectionId, string name)
    {
        var outcome = await collab.JoinAsync(boardId, connectionId, name, null, null, CancellationToken.None);

        return Assert.IsType<Joined>(outcome.Value);
    }
}
