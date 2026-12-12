namespace ExCollab.Infra.Repositories;

// ids go to the database as text: SQLite would otherwise store a Guid as a BLOB
[DapperAot]
public class BoardSnapshotRepository(
    ILogger<BoardSnapshotRepository> logger,
    DbDataSource dataSource,
    IBoardSnapshotSql boardSnapshotSql,
    IBoardSql boardSql,
    IBoardSearchDialect searchDialect) : IBoardSnapshotRepository
{
    public async Task<IReadOnlyList<Guid>> GetBoardIdsToSnapshotAsync(
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardSnapshotRepository:GetBoardIdsToSnapshot", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var ids = await connection.QueryAsync<string>(
            boardSnapshotSql.SelectBoardIdsToSnapshot,
            new { afterId = afterId?.ToString() ?? "", limit });

        return [.. ids.Select(Guid.Parse)];
    }

    public async Task<IReadOnlyList<Guid>> GetBoardIdsWithMoreSnapshotsAsync(
        int snapshotsToKeep,
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardSnapshotRepository:GetBoardIdsWithMoreSnapshots", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var ids = await connection.QueryAsync<string>(
            boardSnapshotSql.SelectBoardIdsWithMoreSnapshots,
            new { snapshotsToKeep, afterId = afterId?.ToString() ?? "", limit });

        return [.. ids.Select(Guid.Parse)];
    }

    public async Task InsertSnapshotAsync(
        BoardSnapshot boardSnapshot,
        IReadOnlyList<string> fileIds,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardSnapshotRepository:InsertSnapshot", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var snapshotId = boardSnapshot.Id.ToString();

            await connection.ExecuteAsync(
                boardSnapshotSql.InsertSnapshot,
                new
                {
                    snapshotId,
                    boardId = boardSnapshot.BoardId.ToString(),
                    takenAt = boardSnapshot.TakenAt.UtcDateTime,
                    elementCount = boardSnapshot.ElementCount,
                    // typed as object: Dapper.AOT expands a byte[] parameter like a list
                    data = (object)boardSnapshot.Data
                },
                transaction);

            foreach (var fileId in fileIds)
            {
                await connection.ExecuteAsync(
                    boardSnapshotSql.InsertSnapshotFile,
                    new { snapshotId, fileId },
                    transaction);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<SnapshotSummary>> GetSnapshotsAsync(
        Guid boardId,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardSnapshotRepository:GetSnapshots", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<SnapshotSummaryRow>(
            boardSnapshotSql.SelectSnapshots,
            new { boardId = boardId.ToString() });

        return [.. rows.Select(r => r.ToSnapshotSummary())];
    }

    public async Task<BoardSnapshot?> GetSnapshotAsync(
        Guid boardId,
        Guid snapshotId,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardSnapshotRepository:GetSnapshot", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var row = await connection.QueryFirstOrDefaultAsync<BoardSnapshotRow>(
            boardSnapshotSql.SelectSnapshot,
            new { snapshotId = snapshotId.ToString(), boardId = boardId.ToString() });

        return row?.ToBoardSnapshot();
    }

    public async Task DeleteSnapshotAsync(Guid snapshotId, CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardSnapshotRepository:DeleteSnapshot", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            boardSnapshotSql.DeleteSnapshot,
            new { snapshotId = snapshotId.ToString() });
    }

    public async Task RestoreSnapshotAsync(
        BoardSnapshot boardSnapshot,
        Board newBoard,
        IReadOnlyList<ElementEntry> elements,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardSnapshotRepository:RestoreSnapshot", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await BoardCommands.InsertBoardAsync(connection, transaction, boardSql, searchDialect, newBoard);

            await BoardCommands.UpsertElementsAsync(
                connection,
                transaction,
                boardSql,
                newBoard.Id,
                elements,
                newBoard.CreatedAt);

            await connection.ExecuteAsync(
                boardSnapshotSql.CopySnapshotFiles,
                new
                {
                    newBoardId = newBoard.Id.ToString(),
                    createdAt = newBoard.CreatedAt.UtcDateTime,
                    boardId = boardSnapshot.BoardId.ToString(),
                    snapshotId = boardSnapshot.Id.ToString()
                },
                transaction);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
