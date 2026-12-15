namespace Inkbar.Core.Services;

// the boards in memory (docs/architecture.md 5.4)
public sealed class BoardRegistry(
    ILogger<BoardRegistry> logger,
    IBoardRepository repository,
    IOptions<CollabOptions> collabOptions,
    IOptions<ResidencyOptions> residencyOptions,
    TimeProvider timeProvider) : IDisposable
{
    // Lazy runs each load once, however many callers ask for the board at once
    private readonly ConcurrentDictionary<Guid, Lazy<Task<OpenOutcome>>> entries = new();

    private readonly SemaphoreSlim loadSlots = new(
        residencyOptions.Value.MaxConcurrentLoads,
        residencyOptions.Value.MaxConcurrentLoads);

    private readonly Lock budgetSync = new();

    public async Task<OpenOutcome> OpenAsync(Guid boardId, CancellationToken cancellationToken)
    {
        while (true)
        {
            var entry = entries.GetOrAdd(boardId, id => new Lazy<Task<OpenOutcome>>(() => LoadAsync(id)));

            OpenOutcome outcome;

            try
            {
                // the load itself is shared and never cancelled; a caller only
                // stops waiting for it
                outcome = await entry.Value.WaitAsync(cancellationToken);
            }
            catch when (entry.Value.IsFaulted)
            {
                // a failed load is not kept, so the next caller tries again
                entries.TryRemove(new(boardId, entry));
                throw;
            }

            // the board was held, and the hold has removed its entry
            if (outcome.Value is null)
                continue;

            if (outcome.Value is BoardSession { IsEvicted: false, IsDeleted: true })
                return new BoardNotFound(boardId);

            if (outcome.Value is BoardSession { IsEvicted: false })
                return outcome;

            // an evicted board, an unknown board or a refused load is not kept
            entries.TryRemove(new(boardId, entry));

            if (outcome.Value is not BoardSession)
                return outcome;
        }
    }

    public async Task<JoinBoardOutcome> JoinAsync(
        Guid boardId,
        BoardMember member,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var outcome = await OpenAsync(boardId, cancellationToken);

            switch (outcome)
            {
                case BoardNotFound boardNotFound:
                    return boardNotFound;
                case ServerBusy serverBusy:
                    return serverBusy;
                case BoardSession boardSession:
                    var admission = boardSession.TryAddMember(member);

                    if (admission == MemberAdmission.Added)
                        return boardSession;

                    if (admission == MemberAdmission.BoardFull)
                        return new BoardFull(boardId);

                    // evicted or deleted between open and join: open it again
                    break;
            }
        }
    }

    // null when the board is in memory or being loaded; while it is held, opening
    // it waits, so nobody joins a board that maintenance is cleaning or deleting
    public BoardHold? TryHold(Guid boardId)
    {
        TaskCompletionSource<OpenOutcome> released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Lazy<Task<OpenOutcome>> entry = new(released.Task);

        if (!entries.TryAdd(boardId, entry))
            return null;

        return new BoardHold(() =>
        {
            entries.TryRemove(new(boardId, entry));

            released.TrySetResult(default);
        });
    }

    // called after the board was marked in the database: a load that starts now
    // does not find it, and one that is still running is waited for
    public async Task MarkDeletedAsync(Guid boardId)
    {
        if (!entries.TryGetValue(boardId, out var entry))
            return;

        try
        {
            var outcome = await entry.Value;

            if (outcome.Value is BoardSession boardSession)
            {
                boardSession.MarkDeleted();
            }
        }
        catch when (entry.Value.IsFaulted)
        {
            // the load failed, so the board is not in memory
        }
    }

    public bool IsInMemory(Guid boardId)
    {
        return entries.TryGetValue(boardId, out var entry)
            && entry.IsValueCreated
            && entry.Value.IsCompletedSuccessfully
            && entry.Value.Result.Value is BoardSession { IsEvicted: false, IsDeleted: false };
    }

    public IReadOnlyList<BoardSession> GetSessions()
    {
        List<BoardSession> sessions = [];

        foreach (var entry in entries.Values)
        {
            if (entry.IsValueCreated
                && entry.Value.IsCompletedSuccessfully
                && entry.Value.Result.Value is BoardSession { IsEvicted: false } boardSession)
            {
                sessions.Add(boardSession);
            }
        }

        return sessions;
    }

    public long GetResidentBytes() => GetSessions().Sum(s => s.ResidentBytes);

    // drops boards that have had no members, no unsaved changes and no
    // activity for Residency:EvictAfterSeconds
    public int EvictIdle()
    {
        var idleBefore = timeProvider
            .GetUtcNow()
            .AddSeconds(-residencyOptions.Value.EvictAfterSeconds);

        var evictedCount = 0;

        foreach (var boardSession in GetSessions())
        {
            if (TryEvict(boardSession, idleBefore))
            {
                evictedCount++;
            }
        }

        return evictedCount;
    }

    public void Dispose() => loadSlots.Dispose();

    private async Task<OpenOutcome> LoadAsync(Guid boardId)
    {
        await loadSlots.WaitAsync();

        try
        {
            using TimeIt timeIt = new("BoardRegistry:LoadBoard", logger);

            var board = await repository.GetBoardAsync(boardId, CancellationToken.None);

            if (board == null)
                return new BoardNotFound(boardId);

            var elements = await repository.GetElementsAsync(boardId, CancellationToken.None);

            BoardSession boardSession = new(boardId, elements, board.LastActivityAt, collabOptions.Value, timeProvider);

            if (!TryMakeRoom(boardSession.ResidentBytes))
            {
                logger.LogWarning("Refused to load board {BoardId}: the memory budget is used by " +
                    "boards with members or unsaved changes", boardId);

                return new ServerBusy(boardId);
            }

            logger.LogInformation("Loaded board {BoardId} with {ElementCount} elements", boardId, elements.Count);

            return boardSession;
        }
        finally
        {
            loadSlots.Release();
        }
    }

    // evicts idle saved boards, least recently active first, ignoring the grace
    // period; loads that finish at the same moment may overshoot the budget a
    // little, which the budget's margin below the process limit absorbs
    private bool TryMakeRoom(long neededBytes)
    {
        lock (budgetSync)
        {
            var maxResidentBytes = residencyOptions.Value.MaxResidentBytes;

            var residentBytes = GetResidentBytes();

            if (residentBytes + neededBytes <= maxResidentBytes)
                return true;

            var now = timeProvider.GetUtcNow();

            foreach (var boardSession in GetSessions().OrderBy(s => s.LastActivityAt))
            {
                var sessionBytes = boardSession.ResidentBytes;

                if (TryEvict(boardSession, now))
                {
                    residentBytes -= sessionBytes;
                }

                if (residentBytes + neededBytes <= maxResidentBytes)
                    return true;
            }

            return false;
        }
    }

    private bool TryEvict(BoardSession boardSession, DateTimeOffset idleBefore)
    {
        if (!boardSession.TryMarkEvicted(idleBefore))
            return false;

        // a newer load of the same board may already sit in the entry; only the
        // entry holding this session is removed
        if (entries.TryGetValue(boardSession.BoardId, out var entry)
            && entry.IsValueCreated
            && entry.Value.IsCompletedSuccessfully
            && ReferenceEquals(entry.Value.Result.Value, boardSession))
        {
            entries.TryRemove(new(boardSession.BoardId, entry));
        }

        logger.LogInformation("Evicted board {BoardId} from memory", boardSession.BoardId);

        return true;
    }
}
