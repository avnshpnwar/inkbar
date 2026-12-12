namespace ExCollab.Infra.Repositories;

// writes that more than one repository makes inside its own transaction
[DapperAot]
internal static class BoardCommands
{
    public static async Task InsertBoardAsync(
        DbConnection connection,
        DbTransaction transaction,
        IBoardSql boardSql,
        IBoardSearchDialect searchDialect,
        Board board)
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
    }

    // the SQL applies the merge rule, so a stale element never overwrites a newer row
    public static async Task UpsertElementsAsync(
        DbConnection connection,
        DbTransaction transaction,
        IBoardSql boardSql,
        Guid boardId,
        IReadOnlyList<ElementEntry> elements,
        DateTimeOffset now)
    {
        var id = boardId.ToString();

        var updatedAt = now.UtcDateTime;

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
    }
}
