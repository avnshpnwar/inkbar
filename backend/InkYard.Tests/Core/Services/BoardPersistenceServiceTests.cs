namespace InkYard.Tests.Core.Services;

public sealed class BoardPersistenceServiceTests : IDisposable
{
    private readonly FakeTimeProvider timeProvider = new(T0);

    private readonly InMemoryBoardRepository repository = new();

    private readonly BoardRegistry registry;

    private readonly BoardPersistenceService persistence;

    public BoardPersistenceServiceTests()
    {
        registry = new BoardRegistry(
            NullLogger<BoardRegistry>.Instance,
            repository,
            Options.Create(new CollabOptions()),
            Options.Create(new ResidencyOptions()),
            timeProvider);

        persistence = new BoardPersistenceService(
            NullLogger<BoardPersistenceService>.Instance,
            repository,
            registry,
            Options.Create(new PersistenceOptions()),
            new BoardMetrics(new RecordingMeterFactory(), registry),
            timeProvider);
    }

    public void Dispose() => registry.Dispose();

    [Fact]
    public async Task BoardWithMembersIsSavedAfterTheAutosaveDelayAsync()
    {
        var boardSession = await JoinBoardAsync();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        timeProvider.Advance(TimeSpan.FromSeconds(5));

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.Empty(repository.SavedBatches);

        timeProvider.Advance(TimeSpan.FromSeconds(5));

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.Single(repository.SavedBatches);

        Assert.Null(boardSession.OldestUnsavedAt);
    }

    [Fact]
    public async Task BoardWithoutMembersIsSavedRightAwayAsync()
    {
        var boardSession = await JoinBoardAsync();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        boardSession.RemoveMember("u1");

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.Single(repository.SavedBatches);
    }

    [Fact]
    public async Task RequestedSaveDoesNotWaitForTheAutosaveDelayAsync()
    {
        var boardSession = await JoinBoardAsync();

        // nothing to save, so the request must not count for the next change
        boardSession.RequestSave();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.Empty(repository.SavedBatches);

        boardSession.RequestSave();

        boardSession.RequestSave();

        await persistence.RunOnceAsync(CancellationToken.None);

        boardSession.ApplyElements([Element("a", 2, 1)]);

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.Single(repository.SavedBatches);
    }

    [Fact]
    public async Task RequestedSavesDoNotSkipTheRetryDelayAsync()
    {
        var boardSession = await JoinBoardAsync();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        repository.FailingSaves = 1;

        boardSession.RequestSave();

        await persistence.RunOnceAsync(CancellationToken.None);

        boardSession.RequestSave();

        await RunAtAsync(0.5);

        Assert.Equal(1, repository.SaveAttempts);

        // long before the autosave delay
        await RunAtAsync(1);

        Assert.Single(repository.SavedBatches);
    }

    [Fact]
    public async Task OnlyChangedElementsAreWrittenAsync()
    {
        var boardSession = await JoinBoardAsync(Element("s1", 1, 1), Element("s2", 1, 1));

        boardSession.ApplyElements([Element("a", 1, 1), Element("s1", 1, 1)]);

        timeProvider.Advance(TimeSpan.FromSeconds(10));

        await persistence.RunOnceAsync(CancellationToken.None);

        var saved = Assert.Single(repository.SavedBatches);

        Assert.Equal("a", Assert.Single(saved).ElementId);
    }

    [Fact]
    public async Task FailedSaveRetriesWithBackoffUntilItSucceedsAsync()
    {
        var boardSession = await JoinBoardAsync();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        repository.FailingSaves = 2;

        // T0 + 10 s: first attempt fails, the next one waits 1 s
        timeProvider.Advance(TimeSpan.FromSeconds(10));

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.True(persistence.HasFailingSaves);

        await RunAtAsync(10.5);

        Assert.Equal(1, repository.SaveAttempts);

        // T0 + 11 s: second attempt fails, the next one waits 2 s
        await RunAtAsync(11);

        await RunAtAsync(12);

        Assert.Equal(2, repository.SaveAttempts);

        await RunAtAsync(13);

        Assert.Equal(3, repository.SaveAttempts);

        Assert.False(persistence.HasFailingSaves);

        Assert.Null(boardSession.OldestUnsavedAt);

        Assert.Single(repository.SavedBatches);
    }

    [Fact]
    public async Task EditDuringASaveIsSavedByTheNextRunAsync()
    {
        var boardSession = await JoinBoardAsync();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        boardSession.RemoveMember("u1");

        repository.DuringSave = () => boardSession.ApplyElements([Element("a", 2, 1)]);

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.NotNull(boardSession.OldestUnsavedAt);

        repository.DuringSave = null;

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.Null(boardSession.OldestUnsavedAt);

        Assert.Equal(2, repository.SavedBatches[1][0].Version);
    }

    [Fact]
    public async Task ShutdownFlushSavesEveryBoardWithChangesAsync()
    {
        var first = await JoinBoardAsync();

        var second = await JoinBoardAsync();

        var unchanged = await JoinBoardAsync();

        first.ApplyElements([Element("a", 1, 1)]);

        second.ApplyElements([Element("b", 1, 1)]);

        Assert.Equal(0, await persistence.FlushAllAsync(CancellationToken.None));

        Assert.Equal(2, repository.SavedBatches.Count);

        Assert.Null(first.OldestUnsavedAt);

        Assert.Null(second.OldestUnsavedAt);

        Assert.Null(unchanged.OldestUnsavedAt);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public async Task ShutdownFlushRetriesAndReportsUnsavedBoardsAsync(int failingSaves, int expectedUnsaved)
    {
        var boardSession = await JoinBoardAsync();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        repository.FailingSaves = failingSaves;

        var flush = persistence.FlushAllAsync(CancellationToken.None);

        // the flush waits on the fake clock between attempts
        while (!flush.IsCompleted)
        {
            timeProvider.Advance(TimeSpan.FromSeconds(1));

            await Task.Yield();
        }

        Assert.Equal(expectedUnsaved, await flush);

        Assert.Equal(3, repository.SaveAttempts);

        Assert.Equal(expectedUnsaved == 0, boardSession.OldestUnsavedAt == null);
    }

    [Fact]
    public async Task OverlappingFlushesSaveEachChangeOnceAsync()
    {
        var boardSession = await JoinBoardAsync();

        boardSession.ApplyElements([Element("a", 1, 1)]);

        var second = Task.FromResult(0);

        repository.DuringSave = () =>
        {
            repository.DuringSave = null;

            second = Task.Run(() => persistence.FlushAllAsync(CancellationToken.None));

            // without the flush lock the second flush saves before this returns
            SpinWait.SpinUntil(() => repository.SaveAttempts > 1, TimeSpan.FromMilliseconds(200));
        };

        Assert.Equal(0, await persistence.FlushAllAsync(CancellationToken.None));

        Assert.Equal(0, await second);

        Assert.Equal(1, repository.SaveAttempts);
    }

    [Fact]
    public async Task RunEvictsIdleBoardsAsync()
    {
        var boardSession = await JoinBoardAsync();

        boardSession.RemoveMember("u1");

        timeProvider.Advance(TimeSpan.FromSeconds(61));

        await persistence.RunOnceAsync(CancellationToken.None);

        Assert.True(boardSession.IsEvicted);

        Assert.Empty(registry.GetSessions());
    }

    private async Task<BoardSession> JoinBoardAsync(params ElementEntry[] storedElements)
    {
        var boardId = repository.AddBoard(storedElements);

        var outcome = await registry.JoinAsync(boardId, Member("u1"), CancellationToken.None);

        return Assert.IsType<BoardSession>(outcome.Value);
    }

    private async Task RunAtAsync(double secondsAfterT0)
    {
        timeProvider.SetUtcNow(T0.AddSeconds(secondsAfterT0));

        await persistence.RunOnceAsync(CancellationToken.None);
    }
}
