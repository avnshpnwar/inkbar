namespace ExCollab.Core.Plugins;

public interface IBoardFileRepository
{
    // false when the board already has a file with this id
    Task<bool> InsertFileAsync(BoardFile boardFile, CancellationToken cancellationToken);

    // restarts the grace period of a file that is uploaded again; false when the
    // board has no such file
    Task<bool> RenewFileAsync(
        Guid boardId,
        string fileId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<long> GetTotalFileBytesAsync(Guid boardId, CancellationToken cancellationToken);

    // files created before the cutoff that no element row and no snapshot uses;
    // returns how many were deleted, at most limit
    Task<int> DeleteOrphanFilesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        int limit,
        CancellationToken cancellationToken);

    Task<BoardFile?> GetFileAsync(
        Guid boardId,
        string fileId,
        CancellationToken cancellationToken);
}
