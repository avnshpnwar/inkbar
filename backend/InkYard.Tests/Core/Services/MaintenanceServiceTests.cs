namespace InkYard.Tests.Core.Services;

public sealed class MaintenanceServiceTests : IAsyncLifetime, IDisposable
{
    private readonly SqliteTestDatabase database = new();

    private readonly FakeTimeProvider timeProvider = new(T0);

    private readonly BoardRepository boardRepository;

    private readonly BoardFileRepository fileRepository;

    private readonly BoardSnapshotRepository snapshotRepository;

    private readonly BoardRegistry registry;

    private readonly SnapshotService snapshotService;

    private readonly BoardPersistenceService persistence;

    public MaintenanceServiceTests()
    {
        boardRepository = database.CreateRepository();

        fileRepository = database.CreateFileRepository();

        snapshotRepository = database.CreateSnapshotRepository();

        registry = new BoardRegistry(
            NullLogger<BoardRegistry>.Instance,
            boardRepository,
            Options.Create(new CollabOptions()),
            Options.Create(new ResidencyOptions()),
            timeProvider);

        persistence = new BoardPersistenceService(
            NullLogger<BoardPersistenceService>.Instance,
            boardRepository,
            registry,
            Options.Create(new PersistenceOptions()),
            new BoardMetrics(new RecordingMeterFactory(), registry),
            timeProvider);

        snapshotService = new SnapshotService(boardRepository, snapshotRepository, persistence, timeProvider);
    }

    public Task InitializeAsync() => database.MigrateAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        registry.Dispose();

        database.Dispose();
    }

    [Theory]
    [InlineData("2026-12-12T02:59:59Z", "2026-12-12T03:00:00Z")]
    [InlineData("2026-12-12T03:00:00Z", "2026-12-13T03:00:00Z")]
    [InlineData("2026-12-31T18:00:00Z", "2027-01-01T03:00:00Z")]
    [InlineData("2026-12-12T04:00:00+05:30", "2026-12-12T03:00:00Z")]
    public void NextRunIsTheFirstMomentAfterNow(string now, string expected)
    {
        var nextRun = MaintenanceService.GetNextRun(DateTimeOffset.Parse(now), new TimeOnly(3, 0));

        Assert.Equal(DateTimeOffset.Parse(expected), nextRun);

        Assert.Equal(TimeSpan.Zero, nextRun.Offset);
    }

    [Fact]
    public async Task OnlyChangedBoardsGetASnapshotAndTheNewestAreKeptAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        var unchangedBoard = await CreateBoardAsync(boardRepository);

        await SaveAsync(unchangedBoard.Id, Element("a", 1, 1));

        for (var version = 1; version <= 5; version++)
        {
            await SaveAsync(board.Id, Element("a", version, 1));

            timeProvider.Advance(TimeSpan.FromDays(1));

            await RunAsync();
        }

        var snapshots = await snapshotRepository.GetSnapshotsAsync(board.Id, CancellationToken.None);

        Assert.Equal([T0.AddDays(5), T0.AddDays(4), T0.AddDays(3)], snapshots.Select(s => s.TakenAt));

        Assert.Single(await snapshotRepository.GetSnapshotsAsync(unchangedBoard.Id, CancellationToken.None));
    }

    [Fact]
    public async Task SnapshotHoldsUnsavedChangesWithoutDeletedElementsAsync()
    {
        var boardSession = await JoinNewBoardAsync();

        boardSession.ApplyElements(
        [
            Element("live", 1, 1, """{"id":"live","version":1,"versionNonce":1}"""),
            Element("gone", 2, 1, """{"id":"gone","version":2,"versionNonce":1,"isDeleted":true}""", isDeleted: true)
        ]);

        await RunAsync();

        var summary = Assert.Single(
            await snapshotRepository.GetSnapshotsAsync(boardSession.BoardId, CancellationToken.None));

        Assert.Equal(1, summary.ElementCount);

        var snapshot = await snapshotRepository.GetSnapshotAsync(
            boardSession.BoardId,
            summary.Id,
            CancellationToken.None);

        Assert.Equal("live", Assert.Single(SnapshotCodec.Decode(snapshot!.Data)).ElementId);
    }

    // a save that is still running has an older time than the snapshot, so a
    // snapshot that missed it would never be taken again
    [Fact]
    public async Task SnapshotWaitsForASaveThatIsRunningAsync()
    {
        InMemoryBoardRepository slowRepository = new();

        var boardId = slowRepository.AddBoard();

        using BoardRegistry slowRegistry = new(
            NullLogger<BoardRegistry>.Instance,
            slowRepository,
            Options.Create(new CollabOptions()),
            Options.Create(new ResidencyOptions()),
            timeProvider);

        BoardPersistenceService slowPersistence = new(
            NullLogger<BoardPersistenceService>.Instance,
            slowRepository,
            slowRegistry,
            Options.Create(new PersistenceOptions()),
            new BoardMetrics(new RecordingMeterFactory(), registry),
            timeProvider);

        var opened = await slowRegistry.OpenAsync(boardId, CancellationToken.None);

        Assert.IsType<BoardSession>(opened.Value).ApplyElements([Element("a", 1, 1)]);

        using ManualResetEventSlim saveMayFinish = new();

        TaskCompletionSource saveStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        slowRepository.DuringSave = () =>
        {
            saveStarted.SetResult();

            saveMayFinish.Wait();
        };

        var flush = Task.Run(() => slowPersistence.FlushAllAsync(CancellationToken.None));

        await saveStarted.Task;

        var loadCount = slowRepository.LoadCount;

        SnapshotService slowSnapshots = new(slowRepository, snapshotRepository, slowPersistence, timeProvider);

        // the board exists only in the fake, so storing the snapshot itself fails
        var snapshot = slowSnapshots.TakeSnapshotAsync(boardId, CancellationToken.None);

        Assert.False(snapshot.IsCompleted);

        Assert.Equal(loadCount, slowRepository.LoadCount);

        saveMayFinish.Set();

        await flush;

        await Assert.ThrowsAsync<SqliteException>(() => snapshot);

        Assert.Equal(loadCount + 1, slowRepository.LoadCount);
    }

    [Fact]
    public async Task OldTombstonesAndThenTheirFilesAreDeletedAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        await AddFileAsync(board.Id, "f1");

        await SaveAsync(
            board.Id,
            Element("live", 1, 1),
            Element("gone-1", 1, 1, isDeleted: true, fileId: "f1"),
            Element("gone-2", 1, 1, isDeleted: true),
            Element("gone-3", 1, 1, isDeleted: true));

        timeProvider.Advance(TimeSpan.FromDays(30));

        await RunCleanupAsync(new MaintenanceOptions { DeleteBatchSize = 2 });

        Assert.Equal(4, await database.CountAsync("BoardElements"));

        Assert.Equal(1, await database.CountAsync("BoardFiles"));

        timeProvider.Advance(TimeSpan.FromMinutes(1));

        await RunCleanupAsync(new MaintenanceOptions { DeleteBatchSize = 2 });

        Assert.Equal(1, await database.CountAsync("BoardElements"));

        Assert.Equal(0, await database.CountAsync("BoardFiles"));
    }

    [Fact]
    public async Task BoardInMemoryIsNotCleanedUntilItIsEvictedAsync()
    {
        var boardSession = await JoinNewBoardAsync();

        await AddFileAsync(boardSession.BoardId, "f1");

        timeProvider.Advance(TimeSpan.FromDays(1000));

        await RunAsync();

        Assert.Equal(1, await database.CountAsync("Boards"));

        Assert.Equal(1, await database.CountAsync("BoardFiles"));

        boardSession.RemoveMember("u1");

        timeProvider.Advance(TimeSpan.FromDays(1000));

        Assert.Equal(1, registry.EvictIdle());

        await RunAsync();

        Assert.Equal(0, await database.CountAsync("Boards"));

        // a deleted board is simply unknown, also to someone with an old link
        var reopened = await registry.OpenAsync(boardSession.BoardId, CancellationToken.None);

        Assert.IsType<BoardNotFound>(reopened.Value);
    }

    [Fact]
    public async Task BoardUsedWithinTheRetentionIsKeptAsync()
    {
        var staleBoard = await CreateBoardAsync(boardRepository, "Stale");

        var usedBoard = await CreateBoardAsync(boardRepository, "Used");

        timeProvider.Advance(TimeSpan.FromDays(10));

        var now = timeProvider.GetUtcNow();

        await boardRepository.TouchActivityAsync(usedBoard.Id, now, now, CancellationToken.None);

        timeProvider.Advance(TimeSpan.FromDays(725));

        await RunAsync();

        Assert.Null(await boardRepository.GetBoardAsync(staleBoard.Id, CancellationToken.None));

        Assert.NotNull(await boardRepository.GetBoardAsync(usedBoard.Id, CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task BoardsAreKeptForeverWithoutARetentionAsync(int boardRetentionDays)
    {
        var board = await CreateBoardAsync(boardRepository);

        timeProvider.Advance(TimeSpan.FromDays(5000));

        await RunCleanupAsync(new MaintenanceOptions { BoardRetentionDays = boardRetentionDays });

        Assert.NotNull(await boardRepository.GetBoardAsync(board.Id, CancellationToken.None));
    }

    [Fact]
    public async Task DeletedBoardIsRemovedAfterItsOwnRetentionAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        await boardRepository.MarkDeletedAsync(board.Id, timeProvider.GetUtcNow(), CancellationToken.None);

        timeProvider.Advance(TimeSpan.FromDays(30));

        // unused boards are kept forever, deleted ones are not
        MaintenanceOptions maintenanceOptions = new() { BoardRetentionDays = 0 };

        await RunCleanupAsync(maintenanceOptions);

        Assert.Equal(1, await database.CountAsync("Boards"));

        timeProvider.Advance(TimeSpan.FromMinutes(1));

        await RunCleanupAsync(maintenanceOptions);

        Assert.Equal(0, await database.CountAsync("Boards"));
    }

    [Fact]
    public async Task BoardThatFailsDoesNotStopTheOthersAsync()
    {
        var brokenBoard = await CreateBoardAsync(boardRepository);

        var board = await CreateBoardAsync(boardRepository);

        await SaveAsync(brokenBoard.Id, Element("a", 1, 1));

        await SaveAsync(board.Id, Element("a", 1, 1));

        await database.ExecuteAsync($"""
            CREATE TRIGGER fail_snapshot BEFORE INSERT ON BoardSnapshots
            WHEN NEW.BoardId = '{brokenBoard.Id}'
            BEGIN SELECT RAISE(ABORT, 'broken'); END;
            """);

        timeProvider.Advance(TimeSpan.FromHours(1));

        await RunAsync();

        Assert.Empty(await snapshotRepository.GetSnapshotsAsync(brokenBoard.Id, CancellationToken.None));

        Assert.Single(await snapshotRepository.GetSnapshotsAsync(board.Id, CancellationToken.None));
    }

    // a wrong setting must not keep the cleanup running forever
    [Fact]
    public async Task BatchSizeOfZeroDeletesNothingAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        await SaveAsync(board.Id, Element("gone", 1, 1, isDeleted: true));

        timeProvider.Advance(TimeSpan.FromDays(100));

        await RunCleanupAsync(new MaintenanceOptions { DeleteBatchSize = 0 });

        Assert.Equal(1, await database.CountAsync("BoardElements"));
    }

    private Task RunAsync() => RunCleanupAsync(new MaintenanceOptions());

    private async Task RunCleanupAsync(MaintenanceOptions maintenanceOptions)
    {
        MaintenanceService maintenanceService = new(
            NullLogger<MaintenanceService>.Instance,
            boardRepository,
            fileRepository,
            snapshotRepository,
            registry,
            persistence,
            snapshotService,
            Options.Create(maintenanceOptions),
            timeProvider);

        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));

        await maintenanceService.RunAsync(timeout.Token);
    }

    private async Task<BoardSession> JoinNewBoardAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        var joined = await registry.JoinAsync(board.Id, Member("u1"), CancellationToken.None);

        return Assert.IsType<BoardSession>(joined.Value);
    }

    private Task SaveAsync(Guid boardId, params ElementEntry[] elements)
    {
        ElementEntry[] stored = [.. elements.Select(e => e with { Data = ToJson(e) })];

        return boardRepository.SaveElementsAsync(boardId, stored, timeProvider.GetUtcNow(), CancellationToken.None);
    }

    private static byte[] ToJson(ElementEntry entry) => Encoding.UTF8.GetBytes(
        $$"""{"id":"{{entry.ElementId}}","version":{{entry.Version}},"versionNonce":{{entry.VersionNonce}}}""");

    private Task AddFileAsync(Guid boardId, string fileId)
    {
        BoardFile boardFile = new()
        {
            BoardId = boardId,
            FileId = fileId,
            MimeType = "image/png",
            Data = [1, 2, 3],
            CreatedAt = timeProvider.GetUtcNow()
        };

        return fileRepository.InsertFileAsync(boardFile, CancellationToken.None);
    }
}
