namespace ExCollab.Infra.Repositories.Sqlite;

[DapperAot]
public sealed class SqliteBoardSearchDialect : IBoardSearchDialect
{
    public Task<string?> BuildQueryAsync(
        DbConnection connection,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken)
    {
        return Task.FromResult<string?>(BuildQuery(words));
    }

    // every word is quoted, so words such as "and", "or" or "near" are not
    // read as FTS5 operators
    public static string BuildQuery(IReadOnlyList<string> words)
    {
        return string.Join(" AND ", words.Select(word => "\"" + word.Replace("\"", "\"\"") + "\""));
    }

    // FTS5 has no index on Boards itself; triggers are not possible because the
    // migrator splits scripts on ';', so the repository keeps the copy in sync
    public async Task SyncNameAsync(
        DbConnection connection,
        DbTransaction transaction,
        string boardId,
        string name)
    {
        await connection.ExecuteAsync(
            "DELETE FROM BoardNameSearch WHERE BoardId = @boardId;",
            new { boardId },
            transaction);

        await connection.ExecuteAsync(
            "INSERT INTO BoardNameSearch (BoardId, Name) VALUES (@boardId, @name);",
            new { boardId, name },
            transaction);
    }
}
