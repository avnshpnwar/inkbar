namespace ExCollab.Core.Services;

// autosave and shutdown flush (docs/architecture.md 9); PersistenceWorker only
// calls RunOnceAsync every second and FlushAllAsync on shutdown
public sealed class BoardPersistenceService(
    ILogger<BoardPersistenceService> logger,
    IBoardRepository repository,
    BoardRegistry boardRegistry,
    IOptions<PersistenceOptions> persistenceOptions,
    TimeProvider timeProvider)
{
    private const int MAX_RETRY_DELAY_SECONDS = 60;

    // boards whose last save failed, and when to try again
    private readonly ConcurrentDictionary<Guid, SaveFailure> failures = new();

    public bool HasFailingSaves => !failures.IsEmpty;

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        var autosaveBefore = now.AddSeconds(-persistenceOptions.Value.AutosaveSeconds);

        var dueSessions = boardRegistry
            .GetSessions()
            .Where(s => IsDue(s, autosaveBefore, now))
            .ToList();

        await FlushAsync(dueSessions, cancellationToken);

        boardRegistry.EvictIdle();
    }

    // saves every board with unsaved changes now, ignoring the autosave delay and
    // any retry backoff
    public async Task FlushAllAsync(CancellationToken cancellationToken)
    {
        var unsavedSessions = boardRegistry
            .GetSessions()
            .Where(s => s.OldestUnsavedAt != null)
            .ToList();

        await FlushAsync(unsavedSessions, cancellationToken);
    }

    private bool IsDue(BoardSession boardSession, DateTimeOffset autosaveBefore, DateTimeOffset now)
    {
        var oldestUnsavedAt = boardSession.OldestUnsavedAt;

        if (oldestUnsavedAt == null)
            return false;

        if (failures.TryGetValue(boardSession.BoardId, out var failure) && failure.RetryAt > now)
            return false;

        // a board nobody is on is saved at once, so it can be evicted
        return oldestUnsavedAt <= autosaveBefore || boardSession.MemberCount == 0;
    }

    private async Task FlushAsync(List<BoardSession> boardSessions, CancellationToken cancellationToken)
    {
        if (boardSessions.Count == 0)
            return;

        ParallelOptions parallelOptions = new()
        {
            MaxDegreeOfParallelism = persistenceOptions.Value.MaxConcurrentFlushes,
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(
            boardSessions,
            parallelOptions,
            async (boardSession, token) => await SaveAsync(boardSession, token));
    }

    private async Task SaveAsync(BoardSession boardSession, CancellationToken cancellationToken)
    {
        var saveBatch = boardSession.TakeUnsaved();

        if (saveBatch == null)
            return;

        try
        {
            var now = timeProvider.GetUtcNow();

            await repository.SaveElementsAsync(boardSession.BoardId, saveBatch.Elements, now, cancellationToken);

            boardSession.MarkSaved(saveBatch);

            failures.TryRemove(boardSession.BoardId, out _);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // the changes stay unsaved; the next attempt waits 1, 2, 4 ... 60 s
            var failureCount = failures.TryGetValue(boardSession.BoardId, out var failure) ? failure.Count + 1 : 1;

            var delaySeconds = Math.Min(MAX_RETRY_DELAY_SECONDS, 1 << Math.Min(failureCount - 1, 6));

            failures[boardSession.BoardId] = new SaveFailure(
                failureCount,
                timeProvider.GetUtcNow().AddSeconds(delaySeconds));

            logger.LogWarning(ex, "Saving board {BoardId} failed, keeping {ElementCount} changes unsaved " +
                "and retrying in {DelaySeconds}s", boardSession.BoardId, saveBatch.Elements.Count, delaySeconds);
        }
    }

    private readonly record struct SaveFailure(int Count, DateTimeOffset RetryAt);
}
