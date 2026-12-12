namespace ExCollab.Tests.Fakes;

public sealed class SqliteTestDatabase : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"excollab-tests-{Guid.NewGuid():n}.db");

    public SqliteTestDatabase()
    {
        // without pooling the file is released and can be deleted
        ConnectionString = $"Data Source={path};Pooling=False;Foreign Keys=True";

        DataSource = SqliteFactory.Instance.CreateDataSource(ConnectionString);
    }

    public string ConnectionString { get; }

    public DbDataSource DataSource { get; }

    public BoardRepository CreateRepository(DbDataSource? dataSource = null) => new(
        NullLogger<BoardRepository>.Instance,
        dataSource ?? DataSource,
        new SqliteBoardSql(),
        new SqliteBoardSearchDialect(),
        new SqliteDbErrorClassifier());

    public BoardFileRepository CreateFileRepository() => new(
        NullLogger<BoardFileRepository>.Instance,
        DataSource,
        new SqliteBoardFileSql(),
        new SqliteDbErrorClassifier());

    public BoardSnapshotRepository CreateSnapshotRepository() => new(
        NullLogger<BoardSnapshotRepository>.Instance,
        DataSource,
        new SqliteBoardSnapshotSql(),
        new SqliteBoardSql(),
        new SqliteBoardSearchDialect());

    public async Task MigrateAsync()
    {
        var migrator = new DatabaseMigrator(
            NullLogger<DatabaseMigrator>.Instance,
            TimeProvider.System,
            DataSource,
            new SqliteMigrationDialect());

        await migrator.MigrateAsync();
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);

        await command.ExecuteNonQueryAsync();
    }

    public async Task<long> CountAsync(string table)
    {
        await using var command = DataSource.CreateCommand($"SELECT COUNT(*) FROM {table}");

        return (long)(await command.ExecuteScalarAsync())!;
    }

    public void Dispose()
    {
        DataSource.Dispose();

        File.Delete(path);
    }
}
