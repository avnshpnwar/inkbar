namespace ExCollab.Infra.Repositories;

// ids go to the database as text: SQLite would otherwise store a Guid as a BLOB
[DapperAot]
public class BoardFileRepository(
    ILogger<BoardFileRepository> logger,
    DbDataSource dataSource,
    IBoardFileSql boardFileSql,
    IDbErrorClassifier dbErrorClassifier) : IBoardFileRepository
{
    public async Task<bool> InsertFileAsync(BoardFile boardFile, CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardFileRepository:InsertFile", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        try
        {
            await connection.ExecuteAsync(
                boardFileSql.InsertFile,
                new
                {
                    boardId = boardFile.BoardId.ToString(),
                    fileId = boardFile.FileId,
                    mimeType = boardFile.MimeType,
                    size = boardFile.Data.Length,
                    // typed as object: Dapper.AOT expands a byte[] parameter like a list
                    data = (object)boardFile.Data,
                    createdAt = boardFile.CreatedAt.UtcDateTime
                });

            return true;
        }
        catch (DbException ex) when (dbErrorClassifier.IsDuplicateKey(ex))
        {
            // a concurrent upload of the same file was stored first
            return false;
        }
    }

    public async Task<bool> RenewFileAsync(
        Guid boardId,
        string fileId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var updated = await connection.ExecuteAsync(
            boardFileSql.RenewFile,
            new { boardId = boardId.ToString(), fileId, now = now.UtcDateTime });

        return updated > 0;
    }

    // not timed: the nightly cleanup calls it for every board
    public async Task<int> DeleteOrphanFilesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteAsync(
            boardFileSql.DeleteOrphanFiles,
            new { boardId = boardId.ToString(), cutoff = cutoff.UtcDateTime, limit });
    }

    public async Task<long> GetTotalFileBytesAsync(Guid boardId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<long>(
            boardFileSql.SelectTotalFileBytes,
            new { boardId = boardId.ToString() });
    }

    public async Task<BoardFile?> GetFileAsync(
        Guid boardId,
        string fileId,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardFileRepository:GetFile", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var row = await connection.QueryFirstOrDefaultAsync<BoardFileRow>(
            boardFileSql.SelectFile,
            new { boardId = boardId.ToString(), fileId });

        return row?.ToBoardFile();
    }
}
