namespace InkYard.Core.Services;

// autosave and shutdown flush (docs/architecture.md 9); PersistenceWorker only
// calls RunOnceAsync every second and FlushAllAsync on shutdown
public sealed class BoardPersistenceService(
    ILogger<BoardPersistenceService> logger,
    IBoardRepository repository,
    BoardRegistry boardRegistry,
    IOptions<PersistenceOptions> persistenceOptions,
    BoardMetrics boardMetrics,
    TimeProvider timeProvider)
{
    private const int MAX_RETRY_DELAY_SECONDS = 60;

    private const int MAX_FLUSH_ATTEMPTS = 3;

    private static readonly TimeSpan flushRetryDelay = TimeSpan.FromSeconds(1);

    // one flush at a time: an overlapping one waits and finds nothing left to
    // save. A full channel is the lock, because a SemaphoreSlim could be disposed
    // while the shutdown flush still holds it
    private readonly Channel<bool> flushSlot = Channel.CreateBounded<bool>(1);

    // boards whose last save failed, and when to try again
    private readonly ConcurrentDictionary<Guid, SaveFailure> failures = new();

    public bool HasFailingSaves => !failures.IsEmpty;

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await flushSlot.Writer.WriteAsync(true, cancellationToken);

        try
        {
            var now = timeProvider.GetUtcNow();

            var autosaveBefore = now.AddSeconds(-persistenceOptions.Value.AutosaveSeconds);

            var dueSessions = boardRegistry
                .GetSessions()
                .Where(s => IsDue(s, autosaveBefore, now))
                .ToList();

            await FlushAsync(dueSessions, cancellationToken);
        }
        finally
        {
            flushSlot.Reader.TryRead(out _);
        }

        boardRegistry.EvictIdle();
    }

    // saves every board with unsaved changes now, ignoring the autosave delay and
    // any retry backoff; returns how many boards still have unsaved changes
    public async Task<int> FlushAllAsync(CancellationToken cancellationToken)
    {
        await flushSlot.Writer.WriteAsync(true, cancellationToken);

        try
        {
            for (var attempt = 1; ; attempt++)
            {
                await FlushAsync(GetUnsavedSessions(), cancellationToken);

                var unsavedCount = GetUnsavedSessions().Count;

                if (unsavedCount == 0 || attempt == MAX_FLUSH_ATTEMPTS)
                    return unsavedCount;

                await Task.Delay(flushRetryDelay, timeProvider, cancellationToken);
            }
        }
        finally
        {
            flushSlot.Reader.TryRead(out _);
        }
    }

    // returns once every save that had already started is in the database
    public async Task WaitForRunningSavesAsync(CancellationToken cancellationToken)
    {
        await flushSlot.Writer.WriteAsync(true, cancellationToken);

        flushSlot.Reader.TryRead(out _);
    }

    private List<BoardSession> GetUnsavedSessions()
    {
        return [.. boardRegistry
            .GetSessions()
            .Where(s => s.OldestUnsavedAt != null)];
    }

    private bool IsDue(BoardSession boardSession, DateTimeOffset autosaveBefore, DateTimeOffset now)
    {
        var oldestUnsavedAt = boardSession.OldestUnsavedAt;

        if (oldestUnsavedAt == null)
            return false;

        if (failures.TryGetValue(boardSession.BoardId, out var failure))
            return failure.RetryAt <= now;

        // a board nobody is on is saved at once, so it can be evicted
        return oldestUnsavedAt <= autosaveBefore || boardSession.IsSaveRequested || boardSession.MemberCount == 0;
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

            var startedAt = timeProvider.GetTimestamp();

            await repository.SaveElementsAsync(boardSession.BoardId, saveBatch.Elements, now, cancellationToken);

            boardMetrics.RecordSave(timeProvider.GetElapsedTime(startedAt));

            boardSession.MarkSaved(saveBatch);

            failures.TryRemove(boardSession.BoardId, out _);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            boardMetrics.RecordFailedSave();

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
