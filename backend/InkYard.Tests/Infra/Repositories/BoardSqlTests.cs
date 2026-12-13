namespace InkYard.Tests.Infra.Repositories;

public sealed partial class BoardSqlTests
{
    // InnoDB defaults: tokens of 3+ characters, stopwords in any case
    private static readonly FullTextSettings mySqlDefaults = new(
        3,
        new HashSet<string>(["of", "the"], StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void EveryDatabaseUsesTheSameParameters()
    {
        var mySql = GetStatements(new MySqlBoardSql()).Select(GetParameters);

        var sqlite = GetStatements(new SqliteBoardSql()).Select(GetParameters);

        Assert.All(sqlite, parameters => Assert.NotEmpty(parameters));

        Assert.Equal(sqlite, mySql);
    }

    [Fact]
    public void EveryDatabaseUsesTheSameFileParameters()
    {
        var mySql = GetStatements(new MySqlBoardFileSql()).Select(GetParameters);

        var sqlite = GetStatements(new SqliteBoardFileSql()).Select(GetParameters);

        Assert.All(sqlite, parameters => Assert.NotEmpty(parameters));

        Assert.Equal(sqlite, mySql);
    }

    [Fact]
    public void EveryDatabaseUsesTheSameSnapshotParameters()
    {
        var mySql = GetStatements(new MySqlBoardSnapshotSql()).Select(GetParameters);

        var sqlite = GetStatements(new SqliteBoardSnapshotSql()).Select(GetParameters);

        Assert.All(sqlite, parameters => Assert.NotEmpty(parameters));

        Assert.Equal(sqlite, mySql);
    }

    [Fact]
    public void MySqlUpsertAssignsVersionLast()
    {
        var upsert = new MySqlBoardSql().UpsertElement;

        var assignments = upsert[upsert.IndexOf("ON DUPLICATE KEY UPDATE", StringComparison.Ordinal)..];

        Assert.EndsWith("Version = IF(VALUES(Version) > Version, VALUES(Version), Version);", assignments.TrimEnd());

        Assert.True(
            assignments.IndexOf("VersionNonce = ", StringComparison.Ordinal)
                > assignments.IndexOf("Data = ", StringComparison.Ordinal));
    }

    [Fact]
    public void MySqlSearchRequiresEveryIndexedWord()
    {
        var query = MySqlBoardSearchDialect.BuildQuery(["Revenge", "OF", "the", "sith", "ai"], mySqlDefaults);

        Assert.Equal("+Revenge* +sith*", query);
    }

    [Fact]
    public void MySqlSearchWithoutIndexedWordsUsesTheLastWord()
    {
        Assert.Equal("+ro*", MySqlBoardSearchDialect.BuildQuery(["of", "the", "ro"], mySqlDefaults));
    }

    [Fact]
    public void SqliteSearchQuotesEveryWord()
    {
        var query = SqliteBoardSearchDialect.BuildQuery(["rock", "and", "say\"hi"]);

        Assert.Equal("\"rock\"* AND \"and\"* AND \"say\"\"hi\"*", query);
    }

    private static string[] GetStatements(IBoardSql sql) =>
    [
        sql.InsertBoard,
        sql.SelectBoard,
        sql.UpdateBoard,
        sql.UpdateDeletedAt,
        sql.UpdateLastActivity,
        sql.UpdateContentTime,
        sql.SelectSearch,
        sql.SelectElements,
        sql.UpsertElement,
        sql.CopyFiles,
        sql.SelectBoardIds,
        sql.SelectStaleBoardIds,
        sql.DeleteTombstones,
        sql.DeleteStaleBoard
    ];

    private static string[] GetStatements(IBoardFileSql sql) =>
    [
        sql.InsertFile,
        sql.RenewFile,
        sql.DeleteOrphanFiles,
        sql.SelectTotalFileBytes,
        sql.SelectFile
    ];

    private static string[] GetStatements(IBoardSnapshotSql sql) =>
    [
        sql.SelectBoardIdsToSnapshot,
        sql.SelectBoardIdsWithMoreSnapshots,
        sql.InsertSnapshot,
        sql.InsertSnapshotFile,
        sql.SelectSnapshots,
        sql.SelectSnapshot,
        sql.DeleteSnapshot,
        sql.CopySnapshotFiles
    ];

    private static string[] GetParameters(string sql)
    {
        return [.. ParameterRegex()
            .Matches(sql)
            .Select(m => m.Value[1..])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    [GeneratedRegex("@[a-zA-Z]+")]
    private static partial Regex ParameterRegex();
}
