namespace InkYard.Tests.Core.Services;

public sealed class BoardRegistryTests
{
    private const int ELEMENT_BYTES = 1000;

    private readonly FakeTimeProvider timeProvider = new(T0);

    private readonly InMemoryBoardRepository repository = new();

    [Fact]
    public async Task ConcurrentFirstOpensLoadTheBoardOnceAsync()
    {
        var boardId = repository.AddBoard(Element("a", 1, 1));

        repository.LoadGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var registry = NewRegistry();

        var opens = Enumerable
            .Range(0, 10)
            .Select(_ => registry.OpenAsync(boardId, CancellationToken.None))
            .ToList();

        repository.LoadGate.SetResult();

        var outcomes = await Task.WhenAll(opens);

        var boardSession = Assert.IsType<BoardSession>(outcomes[0].Value);

        Assert.All(outcomes, outcome => Assert.Same(boardSession, outcome.Value));

        Assert.Equal(1, repository.LoadCount);
    }

    [Fact]
    public async Task UnknownBoardIsNotFoundAndNotRememberedAsync()
    {
        using var registry = NewRegistry();

        var board = NewBoard("Later");

        var outcome = await registry.OpenAsync(board.Id, CancellationToken.None);

        Assert.IsType<BoardNotFound>(outcome.Value);

        await repository.CreateBoardAsync(board, CancellationToken.None);

        Assert.IsType<BoardSession>((await registry.OpenAsync(board.Id, CancellationToken.None)).Value);
    }

    [Fact]
    public async Task FailedLoadIsNotRememberedAsync()
    {
        var boardId = repository.AddBoard();

        repository.FailingLoads = 1;

        using var registry = NewRegistry();

        await Assert.ThrowsAsync<InvalidOperationException>(() => registry.OpenAsync(boardId, CancellationToken.None));

        Assert.IsType<BoardSession>((await registry.OpenAsync(boardId, CancellationToken.None)).Value);
    }

    [Fact]
    public async Task DeletedBoardIsUnknownButStaysInMemoryUntilItIsSavedAsync()
    {
        var boardId = repository.AddBoard();

        using var registry = NewRegistry();

        var joined = await registry.JoinAsync(boardId, Member("u1"), CancellationToken.None);

        var boardSession = Assert.IsType<BoardSession>(joined.Value);

        boardSession.ApplyElements([Element("a", 1, 1)]);

        await repository.MarkDeletedAsync(boardId, T0, CancellationToken.None);

        await registry.MarkDeletedAsync(boardId);

        Assert.False(registry.IsInMemory(boardId));

        Assert.IsType<BoardNotFound>((await registry.OpenAsync(boardId, CancellationToken.None)).Value);

        Assert.IsType<BoardNotFound>((await registry.JoinAsync(boardId, Member("u2"), CancellationToken.None)).Value);

        // autosave still finds it
        Assert.Same(boardSession, Assert.Single(registry.GetSessions()));
    }

    // the load read the board a moment before it was deleted
    [Fact]
    public async Task BoardDeletedWhileItLoadsIsUnknownAsync()
    {
        var boardId = repository.AddBoard();

        repository.LoadGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var registry = NewRegistry();

        var join = registry.JoinAsync(boardId, Member("u1"), CancellationToken.None);

        await repository.MarkDeletedAsync(boardId, T0, CancellationToken.None);

        var markDeleted = registry.MarkDeletedAsync(boardId);

        Assert.False(markDeleted.IsCompleted);

        repository.LoadGate.SetResult();

        await markDeleted;

        await join;

        Assert.IsType<BoardNotFound>((await registry.OpenAsync(boardId, CancellationToken.None)).Value);
    }

    [Fact]
    public async Task FullBoardRejectsAnotherMemberAsync()
    {
        var boardId = repository.AddBoard();

        using var registry = NewRegistry(new CollabOptions { MaxMembersPerBoard = 2 });

        Assert.IsType<BoardSession>((await registry.JoinAsync(boardId, Member("u1"), CancellationToken.None)).Value);

        Assert.IsType<BoardSession>((await registry.JoinAsync(boardId, Member("u2"), CancellationToken.None)).Value);

        Assert.IsType<BoardFull>((await registry.JoinAsync(boardId, Member("u3"), CancellationToken.None)).Value);
    }

    [Fact]
    public async Task BoardIsEvictedOnlyWhenIdleSavedAndPastTheGracePeriodAsync()
    {
        var boardId = repository.AddBoard();

        using var registry = NewRegistry();

        var joined = await registry.JoinAsync(boardId, Member("u1"), CancellationToken.None);

        var boardSession = Assert.IsType<BoardSession>(joined.Value);

        // 1. a member is on the board
        timeProvider.Advance(TimeSpan.FromSeconds(120));

        Assert.Equal(0, registry.EvictIdle());

        // 2. the last member left 30 s ago, within the 60 s grace period
        boardSession.RemoveMember("u1");

        timeProvider.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(0, registry.EvictIdle());

        // 3. a change is still unsaved
        boardSession.ApplyElements([Element("a", 1, 1)]);

        timeProvider.Advance(TimeSpan.FromSeconds(120));

        Assert.Equal(0, registry.EvictIdle());

        // 4. idle, saved and past the grace period
        boardSession.MarkSaved(boardSession.TakeUnsaved()!);

        Assert.Equal(1, registry.EvictIdle());

        var reopened = await registry.OpenAsync(boardId, CancellationToken.None);

        Assert.NotSame(boardSession, reopened.Value);

        Assert.Equal(2, repository.LoadCount);
    }

    [Fact]
    public async Task JoinDuringEvictionGetsAFreshBoardAsync()
    {
        var boardId = repository.AddBoard(Element("a", 1, 1));

        using var registry = NewRegistry();

        var opened = await registry.OpenAsync(boardId, CancellationToken.None);

        var evicted = Assert.IsType<BoardSession>(opened.Value);

        // marked as evicted, but not yet removed from the registry
        Assert.True(evicted.TryMarkEvicted(timeProvider.GetUtcNow()));

        var joined = await registry.JoinAsync(boardId, Member("u1"), CancellationToken.None);

        var fresh = Assert.IsType<BoardSession>(joined.Value);

        Assert.NotSame(evicted, fresh);

        Assert.NotEqual(evicted.Epoch, fresh.Epoch);

        Assert.Equal(1, fresh.MemberCount);

        Assert.Equal(1, fresh.ElementCount);
    }

    [Fact]
    public async Task BudgetEvictsTheLeastRecentlyActiveIdleBoardAsync()
    {
        using var registry = NewRegistry(residencyOptions: new ResidencyOptions { MaxResidentBytes = 2 * 1300 });

        var oldest = await OpenBoardAsync(registry);

        timeProvider.Advance(TimeSpan.FromSeconds(10));

        var newer = await OpenBoardAsync(registry);

        timeProvider.Advance(TimeSpan.FromSeconds(10));

        var third = await OpenBoardAsync(registry);

        Assert.True(oldest.IsEvicted);

        Assert.False(newer.IsEvicted);

        Assert.Equal(
            new[] { newer.BoardId, third.BoardId }.Order(),
            registry
                .GetSessions()
                .Select(s => s.BoardId)
                .Order());
    }

    [Fact]
    public async Task BudgetWithoutIdleBoardsIsServerBusyAsync()
    {
        using var registry = NewRegistry(residencyOptions: new ResidencyOptions { MaxResidentBytes = 1300 });

        var busyBoardId = repository.AddBoard(Element("a", 1, 1, new string('x', ELEMENT_BYTES)));

        var joined = await registry.JoinAsync(busyBoardId, Member("u1"), CancellationToken.None);

        var busyBoard = Assert.IsType<BoardSession>(joined.Value);

        var otherBoardId = repository.AddBoard(Element("b", 1, 1, new string('x', ELEMENT_BYTES)));

        Assert.IsType<ServerBusy>((await registry.OpenAsync(otherBoardId, CancellationToken.None)).Value);

        // once the first board is idle, it makes room, even within its grace period
        busyBoard.RemoveMember("u1");

        Assert.IsType<BoardSession>((await registry.OpenAsync(otherBoardId, CancellationToken.None)).Value);

        Assert.True(busyBoard.IsEvicted);
    }

    [Fact]
    public async Task BoardInMemoryCannotBeHeldAsync()
    {
        using var registry = NewRegistry();

        var boardSession = await OpenBoardAsync(registry);

        Assert.Null(registry.TryHold(boardSession.BoardId));
    }

    [Fact]
    public async Task OpeningAHeldBoardWaitsAndThenLoadsItAsync()
    {
        var boardId = repository.AddBoard(Element("a", 1, 1));

        using var registry = NewRegistry();

        var boardHold = registry.TryHold(boardId);

        Assert.NotNull(boardHold);

        Assert.Null(registry.TryHold(boardId));

        var opening = registry.OpenAsync(boardId, CancellationToken.None);

        Assert.False(opening.IsCompleted);

        Assert.Equal(0, repository.LoadCount);

        boardHold.Dispose();

        Assert.IsType<BoardSession>((await opening).Value);

        Assert.Equal(1, repository.LoadCount);

        // releasing again must not drop the board that is now in memory
        boardHold.Dispose();

        Assert.True(registry.IsInMemory(boardId));
    }

    private BoardRegistry NewRegistry(
        CollabOptions? collabOptions = null,
        ResidencyOptions? residencyOptions = null)
    {
        return new BoardRegistry(
            NullLogger<BoardRegistry>.Instance,
            repository,
            Options.Create(collabOptions ?? new CollabOptions()),
            Options.Create(residencyOptions ?? new ResidencyOptions()),
            timeProvider);
    }

    private async Task<BoardSession> OpenBoardAsync(BoardRegistry registry)
    {
        var boardId = repository.AddBoard(Element("a", 1, 1, new string('x', ELEMENT_BYTES)));

        var outcome = await registry.OpenAsync(boardId, CancellationToken.None);

        return Assert.IsType<BoardSession>(outcome.Value);
    }
}
