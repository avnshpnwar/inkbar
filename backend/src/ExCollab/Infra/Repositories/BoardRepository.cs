namespace ExCollab.Infra.Repositories;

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
            var boardId = board.Id.ToString();

            await connection.ExecuteAsync(
                boardSql.InsertBoard,
                new
                {
                    boardId,
                    name = board.Name,
                    isSearchable = board.IsSearchable,
                    createdAt = board.CreatedAt.UtcDateTime,
                    updatedAt = board.UpdatedAt.UtcDateTime,
                    lastActivityAt = board.LastActivityAt.UtcDateTime
                },
                transaction);

            await searchDialect.SyncNameAsync(connection, transaction, boardId, board.Name);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            // no token: the rollback must run even when the request was cancelled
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

        if (query == null)
            return [];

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
            var id = boardId.ToString();

            var updatedAt = now.UtcDateTime;

            // the SQL applies the merge rule, so a stale element never overwrites a newer row
            foreach (var element in elements)
            {
                await connection.ExecuteAsync(
                    boardSql.UpsertElement,
                    new
                    {
                        boardId = id,
                        elementId = element.ElementId,
                        version = element.Version,
                        versionNonce = element.VersionNonce,
                        isDeleted = element.IsDeleted,
                        fileId = element.FileId,
                        // typed as object: Dapper.AOT expands a byte[] parameter like a list
                        data = (object)element.Data,
                        updatedAt
                    },
                    transaction);
            }

            await connection.ExecuteAsync(
                boardSql.UpdateContentTime,
                new { boardId = id, now = updatedAt },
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
