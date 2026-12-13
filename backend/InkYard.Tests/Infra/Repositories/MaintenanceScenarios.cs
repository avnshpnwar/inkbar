namespace InkYard.Tests.Infra.Repositories;

// snapshot and cleanup SQL every database must share; SQLite and MySQL tests run
// the same scenarios
public sealed class MaintenanceScenarios(
    IBoardRepository boardRepository,
    IBoardFileRepository fileRepository,
    IBoardSnapshotRepository snapshotRepository)
{
    private const int LIMIT = 100;

    public async Task BoardIsDueUntilASnapshotIsNewerThanItsLastChangeAsync()
    {
        var emptyBoard = await CreateBoardAsync(boardRepository);

        var board = await CreateBoardAsync(boardRepository);

        await SaveAsync(board.Id, T0, Element("a", 1, 1));

        Assert.Equal([board.Id], await GetDueAsync());

        await InsertSnapshotAsync(board.Id, T0.AddMinutes(1));

        Assert.Empty(await GetDueAsync());

        await SaveAsync(board.Id, T0.AddMinutes(2), Element("a", 2, 1));

        Assert.Equal([board.Id], await GetDueAsync());

        Assert.Equal(
            [emptyBoard.Id, board.Id],
            await boardRepository.GetBoardIdsAsync(null, LIMIT, CancellationToken.None));
    }

    public async Task SnapshotRoundTripsAndIsListedNewestFirstAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        var older = await InsertSnapshotAsync(board.Id, T0);

        var newer = await InsertSnapshotAsync(board.Id, T0.AddDays(1));

        var snapshots = await snapshotRepository.GetSnapshotsAsync(board.Id, CancellationToken.None);

        Assert.Equal([newer.Id, older.Id], snapshots.Select(s => s.Id));

        Assert.Equal(T0.AddDays(1), snapshots[0].TakenAt);

        Assert.Equal(TimeSpan.Zero, snapshots[0].TakenAt.Offset);

        var stored = await snapshotRepository.GetSnapshotAsync(board.Id, older.Id, CancellationToken.None);

        Assert.NotNull(stored);

        Assert.Equal(older.Data, stored.Data);

        Assert.Equal(older.ElementCount, stored.ElementCount);

        Assert.Equal(board.Id, stored.BoardId);

        // a snapshot is only reachable through its own board
        Assert.Null(await snapshotRepository.GetSnapshotAsync(Guid.CreateVersion7(), older.Id, CancellationToken.None));
    }

    public async Task OnlyBoardsWithTooManySnapshotsAreListedAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        var otherBoard = await CreateBoardAsync(boardRepository);

        var oldest = await InsertSnapshotAsync(board.Id, T0, "f1");

        await InsertSnapshotAsync(board.Id, T0.AddDays(1));

        await InsertSnapshotAsync(otherBoard.Id, T0);

        Assert.Equal([board.Id], await GetExcessAsync(1));

        Assert.Equal([board.Id, otherBoard.Id], await GetExcessAsync(0));

        await snapshotRepository.DeleteSnapshotAsync(oldest.Id, CancellationToken.None);

        Assert.Empty(await GetExcessAsync(1));
    }

    public async Task RestoreCopiesElementsAndFilesIntoANewBoardAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        var file = BoardFileRepositoryScenarios.NewFile(board.Id, "f1");

        await fileRepository.InsertFileAsync(file, CancellationToken.None);

        await fileRepository.InsertFileAsync(
            BoardFileRepositoryScenarios.NewFile(board.Id, "unrelated"),
            CancellationToken.None);

        var snapshot = await InsertSnapshotAsync(board.Id, T0, "f1");

        var newBoard = NewBoard("Galaxy map (restored)");

        var element = Element("a", 4, 9, """{ "id":"a", "x":1.50 }""", fileId: "f1");

        await snapshotRepository.RestoreSnapshotAsync(snapshot, newBoard, [element], CancellationToken.None);

        var stored = Assert.Single(await boardRepository.GetElementsAsync(newBoard.Id, CancellationToken.None));

        Assert.Equal(element.Data, stored.Data);

        Assert.Equal(element with { Data = stored.Data }, stored);

        var copiedFile = await fileRepository.GetFileAsync(newBoard.Id, "f1", CancellationToken.None);

        Assert.Equal(file.Data, copiedFile?.Data);

        Assert.Null(await fileRepository.GetFileAsync(newBoard.Id, "unrelated", CancellationToken.None));

        Assert.Equal([newBoard.Name], await SearchNamesAsync(boardRepository, "galaxy"));

        Assert.Empty(await boardRepository.GetElementsAsync(board.Id, CancellationToken.None));
    }

    public async Task OnlyOldTombstonesAreDeletedInBatchesAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        var otherBoard = await CreateBoardAsync(boardRepository);

        await SaveAsync(
            board.Id,
            T0.AddDays(-2),
            Element("old-1", 1, 1, isDeleted: true),
            Element("old-2", 1, 1, isDeleted: true),
            Element("old-3", 1, 1, isDeleted: true),
            Element("live", 1, 1));

        await SaveAsync(board.Id, T0, Element("recent", 1, 1, isDeleted: true));

        await SaveAsync(otherBoard.Id, T0.AddDays(-2), Element("other", 1, 1, isDeleted: true));

        Assert.Equal(2, await DeleteTombstonesAsync(board.Id, 2));

        Assert.Equal(1, await DeleteTombstonesAsync(board.Id, 2));

        Assert.Equal(0, await DeleteTombstonesAsync(board.Id, 2));

        var remaining = await boardRepository.GetElementsAsync(board.Id, CancellationToken.None);

        Assert.Equal(["live", "recent"], remaining.Select(e => e.ElementId).Order(StringComparer.Ordinal));

        Assert.Single(await boardRepository.GetElementsAsync(otherBoard.Id, CancellationToken.None));
    }

    public async Task OnlyOldFilesThatNothingUsesAreDeletedAsync()
    {
        var board = await CreateBoardAsync(boardRepository);

        var otherBoard = await CreateBoardAsync(boardRepository);

        foreach (var fileId in (string[])["live", "tombstone", "snapshot", "orphan", "ORPHAN", "renewed"])
        {
            await fileRepository.InsertFileAsync(
                BoardFileRepositoryScenarios.NewFile(board.Id, fileId),
                CancellationToken.None);
        }

        await SaveAsync(
            board.Id,
            T0,
            Element("a", 1, 1, fileId: "live"),
            Element("b", 1, 1, isDeleted: true, fileId: "tombstone"));

        await InsertSnapshotAsync(board.Id, T0, "snapshot");

        // another board's use of the same file id does not count
        await SaveAsync(otherBoard.Id, T0, Element("a", 1, 1, fileId: "orphan"));

        await InsertSnapshotAsync(otherBoard.Id, T0, "orphan");

        Assert.True(await fileRepository.RenewFileAsync(board.Id, "renewed", T0.AddDays(1), CancellationToken.None));

        // created at the cutoff: still within the grace period
        Assert.Equal(0, await DeleteOrphanFilesAsync(board.Id, T0, LIMIT));

        Assert.Equal(1, await DeleteOrphanFilesAsync(board.Id, T0.AddHours(1), 1));

        Assert.Equal(1, await DeleteOrphanFilesAsync(board.Id, T0.AddHours(1), LIMIT));

        Assert.Equal(0, await DeleteOrphanFilesAsync(board.Id, T0.AddHours(1), LIMIT));

        foreach (var fileId in (string[])["live", "tombstone", "snapshot", "renewed"])
        {
            Assert.NotNull(await fileRepository.GetFileAsync(board.Id, fileId, CancellationToken.None));
        }

        Assert.Null(await fileRepository.GetFileAsync(board.Id, "orphan", CancellationToken.None));

        Assert.Null(await fileRepository.GetFileAsync(board.Id, "ORPHAN", CancellationToken.None));
    }

    public async Task StaleBoardIsDeletedWithEverythingItOwnsAsync()
    {
        var board = await CreateBoardAsync(boardRepository, "Forgotten nebula");

        await SaveAsync(board.Id, T0, Element("a", 1, 1, fileId: "f1"));

        await fileRepository.InsertFileAsync(
            BoardFileRepositoryScenarios.NewFile(board.Id, "f1"),
            CancellationToken.None);

        var snapshot = await InsertSnapshotAsync(board.Id, T0, "f1");

        // used exactly at the cutoff: not stale
        Assert.Empty(await GetStaleAsync(T0, DateTimeOffset.UnixEpoch));

        Assert.False(await DeleteStaleAsync(board.Id, T0, DateTimeOffset.UnixEpoch));

        Assert.Equal(["Forgotten nebula"], await SearchNamesAsync(boardRepository, "nebula"));

        Assert.Equal([board.Id], await GetStaleAsync(T0.AddSeconds(1), DateTimeOffset.UnixEpoch));

        Assert.True(await DeleteStaleAsync(board.Id, T0.AddSeconds(1), DateTimeOffset.UnixEpoch));

        Assert.Null(await boardRepository.GetBoardAsync(board.Id, CancellationToken.None));

        Assert.Empty(await boardRepository.GetElementsAsync(board.Id, CancellationToken.None));

        Assert.Null(await fileRepository.GetFileAsync(board.Id, "f1", CancellationToken.None));

        Assert.Null(await snapshotRepository.GetSnapshotAsync(board.Id, snapshot.Id, CancellationToken.None));

        Assert.Empty(await SearchNamesAsync(boardRepository, "nebula"));
    }

    public async Task DeletedBoardIsHiddenUntilItIsRemovedAsync()
    {
        var board = await CreateBoardAsync(boardRepository, "Secret comet");

        await SaveAsync(board.Id, T0, Element("a", 1, 1, fileId: "f1"));

        await fileRepository.InsertFileAsync(
            BoardFileRepositoryScenarios.NewFile(board.Id, "f1"),
            CancellationToken.None);

        Assert.True(await boardRepository.MarkDeletedAsync(board.Id, T0, CancellationToken.None));

        // a second delete must not restart the retention
        Assert.False(await boardRepository.MarkDeletedAsync(board.Id, T0.AddDays(1), CancellationToken.None));

        Assert.Null(await boardRepository.GetBoardAsync(board.Id, CancellationToken.None));

        Assert.Null(await fileRepository.GetFileAsync(board.Id, "f1", CancellationToken.None));

        Assert.Empty(await SearchNamesAsync(boardRepository, "comet"));

        Assert.Empty(await GetDueAsync());

        Assert.False(
            await boardRepository.UpdateBoardAsync(board.Id, "New", true, T0.AddDays(1), CancellationToken.None));

        // the drawing is still there, for someone with access to the database
        Assert.Single(await boardRepository.GetElementsAsync(board.Id, CancellationToken.None));

        Assert.Empty(await GetStaleAsync(DateTimeOffset.UnixEpoch, deletedBefore: T0));

        Assert.False(await DeleteStaleAsync(board.Id, DateTimeOffset.UnixEpoch, deletedBefore: T0));

        var later = T0.AddSeconds(1);

        Assert.Equal([board.Id], await GetStaleAsync(DateTimeOffset.UnixEpoch, deletedBefore: later));

        Assert.True(await DeleteStaleAsync(board.Id, DateTimeOffset.UnixEpoch, deletedBefore: later));

        Assert.Empty(await boardRepository.GetElementsAsync(board.Id, CancellationToken.None));
    }

    public async Task PagesContinueAfterTheLastIdAsync()
    {
        List<Guid> boardIds = [];

        for (var i = 0; i < 3; i++)
        {
            var board = await CreateBoardAsync(boardRepository);

            await SaveAsync(board.Id, T0, Element("a", 1, 1));

            boardIds.Add(board.Id);
        }

        var cutoff = T0.AddDays(1);

        var firstPage = boardIds[..2];

        var secondPage = boardIds[2..];

        var last = firstPage[^1];

        Assert.Equal(firstPage, await boardRepository.GetBoardIdsAsync(null, 2, CancellationToken.None));

        Assert.Equal(secondPage, await boardRepository.GetBoardIdsAsync(last, 2, CancellationToken.None));

        Assert.Equal(
            firstPage,
            await boardRepository.GetStaleBoardIdsAsync(cutoff, cutoff, null, 2, CancellationToken.None));

        Assert.Equal(
            secondPage,
            await boardRepository.GetStaleBoardIdsAsync(cutoff, cutoff, last, 2, CancellationToken.None));

        Assert.Equal(firstPage, await snapshotRepository.GetBoardIdsToSnapshotAsync(null, 2, CancellationToken.None));

        Assert.Equal(secondPage, await snapshotRepository.GetBoardIdsToSnapshotAsync(last, 2, CancellationToken.None));
    }

    private Task SaveAsync(
        Guid boardId,
        DateTimeOffset now,
        params ElementEntry[] elements)
    {
        return boardRepository.SaveElementsAsync(boardId, elements, now, CancellationToken.None);
    }

    private async Task<BoardSnapshot> InsertSnapshotAsync(
        Guid boardId,
        DateTimeOffset takenAt,
        params string[] fileIds)
    {
        BoardSnapshot boardSnapshot = new()
        {
            Id = Guid.CreateVersion7(takenAt),
            BoardId = boardId,
            TakenAt = takenAt,
            ElementCount = 7,
            Data = [0, 255, 31, 139]
        };

        await snapshotRepository.InsertSnapshotAsync(boardSnapshot, fileIds, CancellationToken.None);

        return boardSnapshot;
    }

    private Task<IReadOnlyList<Guid>> GetDueAsync() =>
        snapshotRepository.GetBoardIdsToSnapshotAsync(null, LIMIT, CancellationToken.None);

    private Task<IReadOnlyList<Guid>> GetExcessAsync(int snapshotsToKeep) =>
        snapshotRepository.GetBoardIdsWithMoreSnapshotsAsync(snapshotsToKeep, null, LIMIT, CancellationToken.None);

    private Task<IReadOnlyList<Guid>> GetStaleAsync(DateTimeOffset unusedSince, DateTimeOffset deletedBefore) =>
        boardRepository.GetStaleBoardIdsAsync(unusedSince, deletedBefore, null, LIMIT, CancellationToken.None);

    private Task<bool> DeleteStaleAsync(
        Guid boardId,
        DateTimeOffset unusedSince,
        DateTimeOffset deletedBefore)
    {
        return boardRepository.DeleteStaleBoardAsync(boardId, unusedSince, deletedBefore, CancellationToken.None);
    }

    private Task<int> DeleteTombstonesAsync(Guid boardId, int limit) =>
        boardRepository.DeleteTombstonesAsync(boardId, T0.AddDays(-1), limit, CancellationToken.None);

    private Task<int> DeleteOrphanFilesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        int limit)
    {
        return fileRepository.DeleteOrphanFilesAsync(boardId, cutoff, limit, CancellationToken.None);
    }
}
