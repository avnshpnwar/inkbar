namespace ExCollab.Tests.Fakes;

// a throwaway database on the server named by EXCOLLAB_TEST_MYSQL, for example
// "Server=localhost;User ID=root;Password=excollab-root" with dev-compose.yml
public sealed class MySqlTestDatabase : IAsyncDisposable
{
    public const string ENVIRONMENT_VARIABLE = "EXCOLLAB_TEST_MYSQL";

    private readonly string serverConnectionString;

    private readonly string databaseName = $"excollab_test_{Guid.NewGuid():n}";

    private MySqlTestDatabase(string connectionString)
    {
        serverConnectionString = connectionString;

        MySqlConnectionStringBuilder builder = new(connectionString)
        {
            Database = databaseName
        };

        DataSource = new MySqlDataSource(builder.ConnectionString);
    }

    public static bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ENVIRONMENT_VARIABLE));

    public DbDataSource DataSource { get; }

    public static async Task<MySqlTestDatabase> CreateAsync()
    {
        var serverConnectionString = Environment.GetEnvironmentVariable(ENVIRONMENT_VARIABLE)
            ?? throw new InvalidOperationException($"{ENVIRONMENT_VARIABLE} is not set.");

        MySqlTestDatabase database = new(serverConnectionString);

        await database.ExecuteOnServerAsync($"CREATE DATABASE {database.databaseName}");

        return database;
    }

    public BoardRepository CreateRepository() => new(
        NullLogger<BoardRepository>.Instance,
        DataSource,
        new MySqlBoardSql(),
        new MySqlBoardSearchDialect(),
        new MySqlDbErrorClassifier());

    public BoardFileRepository CreateFileRepository() => new(
        NullLogger<BoardFileRepository>.Instance,
        DataSource,
        new MySqlBoardFileSql(),
        new MySqlDbErrorClassifier());

    public BoardSnapshotRepository CreateSnapshotRepository() => new(
        NullLogger<BoardSnapshotRepository>.Instance,
        DataSource,
        new MySqlBoardSnapshotSql(),
        new MySqlBoardSql(),
        new MySqlBoardSearchDialect());

    public async Task MigrateAsync()
    {
        var migrator = new DatabaseMigrator(
            NullLogger<DatabaseMigrator>.Instance,
            TimeProvider.System,
            DataSource,
            new MySqlMigrationDialect());

        await migrator.MigrateAsync();
    }

    public async Task<long> CountAsync(string table)
    {
        await using var command = DataSource.CreateCommand($"SELECT COUNT(*) FROM {table}");

        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();

        await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS {databaseName}");
    }

    private async Task ExecuteOnServerAsync(string sql)
    {
        await using var connection = new MySqlConnection(serverConnectionString);

        await connection.OpenAsync();

        await using var command = new MySqlCommand(sql, connection);

        await command.ExecuteNonQueryAsync();
    }
}

public sealed class MySqlFactAttribute : FactAttribute
{
    public MySqlFactAttribute()
    {
        if (!MySqlTestDatabase.IsConfigured)
        {
            Skip = $"Set {MySqlTestDatabase.ENVIRONMENT_VARIABLE} to run tests against a real MySQL server.";
        }
    }
}
