namespace ExCollab.Core.Plugins;

public interface IBoardFileRepository
{
    // false when the board already has a file with this id
    Task<bool> InsertFileAsync(BoardFile boardFile, CancellationToken cancellationToken);

    Task<bool> FileExistsAsync(
        Guid boardId,
        string fileId,
        CancellationToken cancellationToken);

    Task<long> GetTotalFileBytesAsync(Guid boardId, CancellationToken cancellationToken);

    Task<BoardFile?> GetFileAsync(
        Guid boardId,
        string fileId,
        CancellationToken cancellationToken);
}
