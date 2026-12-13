namespace InkYard.Core.Plugins;

public interface IBoardRepository
{
    Task CreateBoardAsync(Board board, CancellationToken cancellationToken);

    // creates newBoard with the elements and the files they use, which are copied
    // from the board; all or nothing
    Task CopyBoardAsync(
        Guid boardId,
        Board newBoard,
        IReadOnlyList<ElementEntry> elements,
        CancellationToken cancellationToken);

    Task<Board?> GetBoardAsync(Guid boardId, CancellationToken cancellationToken);

    Task<bool> UpdateBoardAsync(
        Guid boardId,
        string name,
        bool isSearchable,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    // hides the board from every other method that returns a board; false when it
    // is unknown or already deleted
    Task<bool> MarkDeletedAsync(
        Guid boardId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<bool> TouchActivityAsync(
        Guid boardId,
        DateTimeOffset now,
        DateTimeOffset staleBefore,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Board>> SearchBoardsAsync(
        IReadOnlyList<string> words,
        int offset,
        int limit,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ElementEntry>> GetElementsAsync(Guid boardId, CancellationToken cancellationToken);

    Task SaveElementsAsync(
        Guid boardId,
        IReadOnlyList<ElementEntry> elements,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    // pages go by id, starting after afterId
    Task<IReadOnlyList<Guid>> GetBoardIdsAsync(
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken);

    // boards nobody used since unusedSince, and boards someone deleted before
    // deletedBefore
    Task<IReadOnlyList<Guid>> GetStaleBoardIdsAsync(
        DateTimeOffset unusedSince,
        DateTimeOffset deletedBefore,
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken);

    // returns how many were deleted, at most limit
    Task<int> DeleteTombstonesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        int limit,
        CancellationToken cancellationToken);

    // removes the board and everything that belongs to it for good; false when it
    // is no longer stale
    Task<bool> DeleteStaleBoardAsync(
        Guid boardId,
        DateTimeOffset unusedSince,
        DateTimeOffset deletedBefore,
        CancellationToken cancellationToken);
}
