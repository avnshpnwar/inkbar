namespace ExCollab.Core.Services;

// snapshots are restored only into a new board (docs/architecture.md D11), so a
// restore never conflicts with people who are drawing
public sealed class SnapshotService(
    IBoardRepository boardRepository,
    IBoardSnapshotRepository boardSnapshotRepository,
    BoardPersistenceService boardPersistenceService,
    TimeProvider timeProvider)
{
    private const string RESTORED_SUFFIX = " (restored)";

    public async Task TakeSnapshotAsync(Guid boardId, CancellationToken cancellationToken)
    {
        // a save is either finished before the read or stamped after takenAt, so
        // a change the snapshot misses makes the board due again the next night
        var takenAt = timeProvider.GetUtcNow();

        await boardPersistenceService.WaitForRunningSavesAsync(cancellationToken);

        var storedElements = await boardRepository.GetElementsAsync(boardId, cancellationToken);

        List<ElementEntry> elements = [.. storedElements.Where(e => !e.IsDeleted)];

        BoardSnapshot boardSnapshot = new()
        {
            Id = Guid.CreateVersion7(takenAt),
            BoardId = boardId,
            TakenAt = takenAt,
            ElementCount = elements.Count,
            Data = SnapshotCodec.Encode(elements)
        };

        List<string> fileIds = [.. elements
            .Select(e => e.FileId)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];

        await boardSnapshotRepository.InsertSnapshotAsync(boardSnapshot, fileIds, cancellationToken);
    }

    public async Task<IReadOnlyList<SnapshotSummary>> GetSnapshotsAsync(
        Guid boardId,
        CancellationToken cancellationToken)
    {
        await GetBoardAsync(boardId, cancellationToken);

        return await boardSnapshotRepository.GetSnapshotsAsync(boardId, cancellationToken);
    }

    public async Task<Board> RestoreSnapshotAsync(
        Guid boardId,
        Guid snapshotId,
        CancellationToken cancellationToken)
    {
        var board = await GetBoardAsync(boardId, cancellationToken);

        var boardSnapshot = await boardSnapshotRepository.GetSnapshotAsync(boardId, snapshotId, cancellationToken)
            ?? throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the snapshot.");

        var now = timeProvider.GetUtcNow();

        Board newBoard = new()
        {
            Id = Guid.CreateVersion7(now),
            Name = GetRestoredName(board.Name),
            IsSearchable = board.IsSearchable,
            CreatedAt = now,
            UpdatedAt = now,
            LastActivityAt = now
        };

        await boardSnapshotRepository.RestoreSnapshotAsync(
            boardSnapshot,
            newBoard,
            SnapshotCodec.Decode(boardSnapshot.Data),
            cancellationToken);

        return newBoard;
    }

    public static string GetRestoredName(string name)
    {
        if (name.EndsWith(RESTORED_SUFFIX, StringComparison.Ordinal))
            return name;

        var length = Math.Min(name.Length, BoardService.MAX_NAME_LENGTH - RESTORED_SUFFIX.Length);

        // never cut an emoji in half
        if (length < name.Length && char.IsHighSurrogate(name[length - 1]))
        {
            length--;
        }

        return name[..length] + RESTORED_SUFFIX;
    }

    private async Task<Board> GetBoardAsync(Guid boardId, CancellationToken cancellationToken)
    {
        return await boardRepository.GetBoardAsync(boardId, cancellationToken)
            ?? throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the board.");
    }
}
