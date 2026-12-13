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

    Task<IReadOnlyList<Guid>> GetStaleBoardIdsAsync(
        DateTimeOffset cutoff,
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken);

    // returns how many were deleted, at most limit
    Task<int> DeleteTombstonesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        int limit,
        CancellationToken cancellationToken);

    // deletes the board and everything that belongs to it; false when it was
    // used after the cutoff
    Task<bool> DeleteStaleBoardAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken);
}
