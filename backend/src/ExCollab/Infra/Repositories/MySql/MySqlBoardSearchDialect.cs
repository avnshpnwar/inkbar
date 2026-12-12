namespace ExCollab.Infra.Repositories.MySql;

[DapperAot]
public sealed class MySqlBoardSearchDialect : IBoardSearchDialect
{
    private FullTextSettings? settings;

    public async Task<string> BuildQueryAsync(
        DbConnection connection,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken)
    {
        // the settings are fixed when the index is built, so one read is enough;
        // two first searches at once both read them, which is harmless
        settings ??= await LoadSettingsAsync(connection);

        return BuildQuery(words, settings);
    }

    // InnoDB matches nothing when a required word was never indexed, so the
    // server's own stopwords and too-short words are dropped first; boolean
    // mode "+" makes every remaining word required. With none left, the last word
    // may be the start of a longer one: "of" finds "Office"
    public static string BuildQuery(
        IReadOnlyList<string> words,
        FullTextSettings settings)
    {
        var indexedWords = words
            .Where(word => word.Length >= settings.MinTokenSize && !settings.Stopwords.Contains(word))
            .ToList();

        if (indexedWords.Count == 0)
            return "+" + words[^1] + "*";

        return string.Join(' ', indexedWords.Select(word => "+" + word + "*"));
    }

    // the FULLTEXT index on Boards.Name follows every write by itself
    public Task SyncNameAsync(
        DbConnection connection,
        DbTransaction transaction,
        string boardId,
        string name)
    {
        return Task.CompletedTask;
    }

    public Task RemoveNameAsync(
        DbConnection connection,
        DbTransaction transaction,
        string boardId)
    {
        return Task.CompletedTask;
    }

    private static async Task<FullTextSettings> LoadSettingsAsync(DbConnection connection)
    {
        var row = await connection.QuerySingleAsync<FullTextSettingsRow>("""
            SELECT @@innodb_ft_min_token_size AS MinTokenSize,
                @@innodb_ft_enable_stopword AS EnableStopword,
                @@innodb_ft_server_stopword_table AS ServerStopwordTable;
            """);

        if (!row.EnableStopword)
            return new(row.MinTokenSize, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        // a DBA may replace the default list with a table named "database/table"
        var stopwordSource = row.ServerStopwordTable is { Length: > 0 } table
            ? string.Join('.', table.Split('/').Select(part => "`" + part.Replace("`", "``") + "`"))
            : "INFORMATION_SCHEMA.INNODB_FT_DEFAULT_STOPWORD";

        var stopwords = await connection.QueryAsync<string>($"SELECT value FROM {stopwordSource};");

        return new(row.MinTokenSize, new HashSet<string>(stopwords, StringComparer.OrdinalIgnoreCase));
    }
}

public sealed record FullTextSettings(int MinTokenSize, IReadOnlySet<string> Stopwords);

[DapperAot]
internal sealed class FullTextSettingsRow
{
    public int MinTokenSize { get; set; }

    public bool EnableStopword { get; set; }

    public string? ServerStopwordTable { get; set; }
}
