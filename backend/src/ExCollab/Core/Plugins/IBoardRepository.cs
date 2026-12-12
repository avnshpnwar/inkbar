namespace ExCollab.Core.Plugins;

public interface IBoardRepository
{
    Task CreateBoardAsync(Board board, CancellationToken cancellationToken);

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
}
