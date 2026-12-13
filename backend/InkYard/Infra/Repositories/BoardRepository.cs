namespace InkYard.Infra.Repositories;

// ids go to the database as text: SQLite would otherwise store a Guid as a BLOB
[DapperAot]
public class BoardRepository(
    ILogger<BoardRepository> logger,
    DbDataSource dataSource,
    IBoardSql boardSql,
    IBoardSearchDialect searchDialect,
    IDbErrorClassifier dbErrorClassifier) : IBoardRepository
{
    private const int MAX_SAVE_ATTEMPTS = 3;

    public async Task CreateBoardAsync(Board board, CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:CreateBoard", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await BoardCommands.InsertBoardAsync(connection, transaction, boardSql, searchDialect, board);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            // no token: the rollback must run even when the request was cancelled
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task CopyBoardAsync(
        Guid boardId,
        Board newBoard,
        IReadOnlyList<ElementEntry> elements,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:CopyBoard", logger);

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
                boardSql.CopyFiles,
                new
                {
                    newBoardId = newBoard.Id.ToString(),
                    createdAt = newBoard.CreatedAt.UtcDateTime,
                    boardId = boardId.ToString()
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

    public async Task<Board?> GetBoardAsync(Guid boardId, CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:GetBoard", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var row = await connection.QueryFirstOrDefaultAsync<BoardRow>(
            boardSql.SelectBoard,
            new { boardId = boardId.ToString() });

        return row?.ToBoard();
    }

    public async Task<bool> UpdateBoardAsync(
        Guid boardId,
        string name,
        bool isSearchable,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:UpdateBoard", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var id = boardId.ToString();

            var updated = await connection.ExecuteAsync(
                boardSql.UpdateBoard,
                new { boardId = id, name, isSearchable, now = now.UtcDateTime },
                transaction);

            if (updated > 0)
            {
                await searchDialect.SyncNameAsync(connection, transaction, id, name);
            }

            await transaction.CommitAsync(cancellationToken);

            return updated > 0;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<bool> MarkDeletedAsync(
        Guid boardId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:MarkDeleted", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var updated = await connection.ExecuteAsync(
            boardSql.UpdateDeletedAt,
            new { boardId = boardId.ToString(), now = now.UtcDateTime });

        return updated > 0;
    }

    public async Task<bool> TouchActivityAsync(
        Guid boardId,
        DateTimeOffset now,
        DateTimeOffset staleBefore,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var updated = await connection.ExecuteAsync(
            boardSql.UpdateLastActivity,
            new { boardId = boardId.ToString(), now = now.UtcDateTime, staleBefore = staleBefore.UtcDateTime });

        return updated > 0;
    }

    public async Task<IReadOnlyList<Board>> SearchBoardsAsync(
        IReadOnlyList<string> words,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:SearchBoards", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var query = await searchDialect.BuildQueryAsync(connection, words, cancellationToken);

        var rows = await connection.QueryAsync<BoardRow>(
            boardSql.SelectSearch,
            new { query, offset, limit });

        return [.. rows.Select(r => r.ToBoard())];
    }

    public async Task<IReadOnlyList<ElementEntry>> GetElementsAsync(
        Guid boardId,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:GetElements", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<BoardElementRow>(
            boardSql.SelectElements,
            new { boardId = boardId.ToString() });

        return [.. rows.Select(r => r.ToElementEntry())];
    }

    public async Task SaveElementsAsync(
        Guid boardId,
        IReadOnlyList<ElementEntry> elements,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (elements.Count == 0)
            return;

        using TimeIt timeIt = new("BoardRepository:SaveElements", logger);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await UpsertElementsAsync(boardId, elements, now, cancellationToken);

                return;
            }
            catch (DbException ex) when (attempt < MAX_SAVE_ATTEMPTS && dbErrorClassifier.IsRetryable(ex))
            {
                logger.LogWarning(ex, "Saving elements of board {BoardId} hit a conflict, " +
                    "retrying... Attempt {Attempt}", boardId, attempt);
            }
        }
    }

    public async Task<IReadOnlyList<Guid>> GetBoardIdsAsync(
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:GetBoardIds", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var ids = await connection.QueryAsync<string>(
            boardSql.SelectBoardIds,
            new { afterId = afterId?.ToString() ?? "", limit });

        return [.. ids.Select(Guid.Parse)];
    }

    public async Task<IReadOnlyList<Guid>> GetStaleBoardIdsAsync(
        DateTimeOffset unusedSince,
        DateTimeOffset deletedBefore,
        Guid? afterId,
        int limit,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:GetStaleBoardIds", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var ids = await connection.QueryAsync<string>(
            boardSql.SelectStaleBoardIds,
            new
            {
                unusedSince = unusedSince.UtcDateTime,
                deletedBefore = deletedBefore.UtcDateTime,
                afterId = afterId?.ToString() ?? "",
                limit
            });

        return [.. ids.Select(Guid.Parse)];
    }

    // not timed: the nightly cleanup calls it for every board
    public async Task<int> DeleteTombstonesAsync(
        Guid boardId,
        DateTimeOffset cutoff,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteAsync(
            boardSql.DeleteTombstones,
            new { boardId = boardId.ToString(), cutoff = cutoff.UtcDateTime, limit });
    }

    public async Task<bool> DeleteStaleBoardAsync(
        Guid boardId,
        DateTimeOffset unusedSince,
        DateTimeOffset deletedBefore,
        CancellationToken cancellationToken)
    {
        using TimeIt timeIt = new("BoardRepository:DeleteStaleBoard", logger);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var id = boardId.ToString();

            var deleted = await connection.ExecuteAsync(
                boardSql.DeleteStaleBoard,
                new
                {
                    boardId = id,
                    unusedSince = unusedSince.UtcDateTime,
                    deletedBefore = deletedBefore.UtcDateTime
                },
                transaction);

            if (deleted > 0)
            {
                await searchDialect.RemoveNameAsync(connection, transaction, id);
            }

            await transaction.CommitAsync(cancellationToken);

            return deleted > 0;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task UpsertElementsAsync(
        Guid boardId,
        IReadOnlyList<ElementEntry> elements,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        // read committed: each upsert locks only its own row, so saves of
        // different boards cannot block each other through gap locks
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await BoardCommands.UpsertElementsAsync(connection, transaction, boardSql, boardId, elements, now);

            await connection.ExecuteAsync(
                boardSql.UpdateContentTime,
                new { boardId = boardId.ToString(), now = now.UtcDateTime },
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
