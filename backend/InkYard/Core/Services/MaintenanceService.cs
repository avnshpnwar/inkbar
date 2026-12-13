namespace InkYard.Core.Services;

// the nightly steps (docs/architecture.md 9); NightlyMaintenanceWorker only
// waits for Maintenance:RunAtUtc. A board that fails is logged and tried again
// the next night
public sealed class MaintenanceService(
    ILogger<MaintenanceService> logger,
    IBoardRepository boardRepository,
    IBoardFileRepository boardFileRepository,
    IBoardSnapshotRepository boardSnapshotRepository,
    BoardRegistry boardRegistry,
    BoardPersistenceService boardPersistenceService,
    SnapshotService snapshotService,
    IOptions<MaintenanceOptions> maintenanceOptions,
    TimeProvider timeProvider)
{
    private const int PAGE_SIZE = 500;

    // the first moment after now at the given time of day
    public static DateTimeOffset GetNextRun(DateTimeOffset now, TimeOnly runAtUtc)
    {
        DateTimeOffset today = new(now.UtcDateTime.Date + runAtUtc.ToTimeSpan(), TimeSpan.Zero);

        return today > now ? today : today.AddDays(1);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("MaintenanceService:Run", logger);

        // 1. Snapshots are read from the database, so save everything first
        var unsavedCount = await boardPersistenceService.FlushAllAsync(cancellationToken);

        if (unsavedCount > 0)
        {
            logger.LogWarning("Maintenance starts with {BoardCount} boards that could not be saved", unsavedCount);
        }

        // 2. Snapshot the boards that changed
        var snapshotCount = await TakeSnapshotsAsync(cancellationToken);

        // 3. Keep the newest snapshots of each board
        var prunedCount = await PruneSnapshotsAsync(cancellationToken);

        // 4. and 5. Old tombstones, then files that nothing uses any more
        var (elementCount, fileCount) = await PurgeBoardContentsAsync(cancellationToken);

        // 6. Boards nobody has used for a long time
        var boardCount = await PurgeStaleBoardsAsync(cancellationToken);

        logger.LogInformation("Maintenance took {SnapshotCount} snapshots and deleted {PrunedCount} snapshots, " +
            "{ElementCount} elements, {FileCount} files and {BoardCount} boards",
            snapshotCount,
            prunedCount,
            elementCount,
            fileCount,
            boardCount);
    }

    private async Task<int> TakeSnapshotsAsync(CancellationToken cancellationToken)
    {
        var snapshotCount = 0;

        Guid? afterId = null;

        while (true)
        {
            var boardIds = await boardSnapshotRepository.GetBoardIdsToSnapshotAsync(
                afterId,
                PAGE_SIZE,
                cancellationToken);

            if (boardIds.Count == 0)
                return snapshotCount;

            // one at a time, so at most one board's elements are in memory
            foreach (var boardId in boardIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await snapshotService.TakeSnapshotAsync(boardId, cancellationToken);

                    snapshotCount++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Taking a snapshot of board {BoardId} failed", boardId);
                }
            }

            afterId = boardIds[^1];
        }
    }

    private async Task<int> PruneSnapshotsAsync(CancellationToken cancellationToken)
    {
        var snapshotsToKeep = maintenanceOptions.Value.SnapshotsToKeep;

        var prunedCount = 0;

        Guid? afterId = null;

        while (true)
        {
            var boardIds = await boardSnapshotRepository.GetBoardIdsWithMoreSnapshotsAsync(
                snapshotsToKeep,
                afterId,
                PAGE_SIZE,
                cancellationToken);

            if (boardIds.Count == 0)
                return prunedCount;

            foreach (var boardId in boardIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var snapshots = await boardSnapshotRepository.GetSnapshotsAsync(boardId, cancellationToken);

                    foreach (var snapshot in snapshots.Skip(snapshotsToKeep))
                    {
                        await boardSnapshotRepository.DeleteSnapshotAsync(snapshot.Id, cancellationToken);

                        prunedCount++;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Pruning the snapshots of board {BoardId} failed", boardId);
                }
            }

            afterId = boardIds[^1];
        }
    }

    private async Task<(int ElementCount, int FileCount)> PurgeBoardContentsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        var tombstoneCutoff = now.AddDays(-maintenanceOptions.Value.TombstoneRetentionDays);

        var fileCutoff = now.AddHours(-maintenanceOptions.Value.OrphanFileGraceHours);

        var elementCount = 0;

        var fileCount = 0;

        Guid? afterId = null;

        while (true)
        {
            var boardIds = await boardRepository.GetBoardIdsAsync(afterId, PAGE_SIZE, cancellationToken);

            if (boardIds.Count == 0)
                return (elementCount, fileCount);

            foreach (var boardId in boardIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // a board in memory may hold changes that bring a deleted element
                // or its file back
                using var boardHold = boardRegistry.TryHold(boardId);

                if (boardHold == null)
                    continue;

                try
                {
                    elementCount += await PurgeTombstonesAsync(boardId, tombstoneCutoff, cancellationToken);

                    fileCount += await PurgeOrphanFilesAsync(boardId, fileCutoff, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Cleaning up board {BoardId} failed", boardId);
                }
            }

            afterId = boardIds[^1];
        }
    }

    // small batches, so no delete holds its locks for long
    private async Task<int> PurgeTombstonesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken)
    {
        var batchSize = maintenanceOptions.Value.DeleteBatchSize;

        var totalCount = 0;

        while (true)
        {
            var deletedCount = await boardRepository.DeleteTombstonesAsync(
                boardId,
                cutoff,
                batchSize,
                cancellationToken);

            totalCount += deletedCount;

            if (deletedCount == 0 || deletedCount < batchSize)
                return totalCount;
        }
    }

    private async Task<int> PurgeOrphanFilesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken)
    {
        var batchSize = maintenanceOptions.Value.DeleteBatchSize;

        var totalCount = 0;

        while (true)
        {
            var deletedCount = await boardFileRepository.DeleteOrphanFilesAsync(
                boardId,
                cutoff,
                batchSize,
                cancellationToken);

            totalCount += deletedCount;

            if (deletedCount == 0 || deletedCount < batchSize)
                return totalCount;
        }
    }

    private async Task<int> PurgeStaleBoardsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        var retentionDays = maintenanceOptions.Value.BoardRetentionDays;

        // no board is older than the epoch, so without a retention all are kept
        var unusedSince = retentionDays > 0 ? now.AddDays(-retentionDays) : DateTimeOffset.UnixEpoch;

        var deletedBefore = now.AddDays(-maintenanceOptions.Value.DeletedBoardRetentionDays);

        var boardCount = 0;

        Guid? afterId = null;

        while (true)
        {
            var boardIds = await boardRepository.GetStaleBoardIdsAsync(
                unusedSince,
                deletedBefore,
                afterId,
                PAGE_SIZE,
                cancellationToken);

            if (boardIds.Count == 0)
                return boardCount;

            foreach (var boardId in boardIds)
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var boardHold = boardRegistry.TryHold(boardId);

                if (boardHold == null)
                    continue;

                try
                {
                    // checks the times again: a rename may have come in between
                    var isDeleted = await boardRepository.DeleteStaleBoardAsync(
                        boardId,
                        unusedSince,
                        deletedBefore,
                        cancellationToken);

                    if (isDeleted)
                    {
                        boardCount++;

                        logger.LogInformation("Removed board {BoardId} for good", boardId);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Removing board {BoardId} failed", boardId);
                }
            }

            afterId = boardIds[^1];
        }
    }
}
