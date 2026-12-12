namespace ExCollab.Infra.Utils.Migrators;

[DapperAot]
public sealed class MySqlMigrationDialect : IMigrationDialect
{
    private const string LOCK_NAME = "excollab_migration_lock";

    private const int LOCK_TIMEOUT_SECONDS = 60;

    public string FolderName => "MySql";

    public string CreateMigrationsTable => """
        CREATE TABLE IF NOT EXISTS ExCollabMigrations (
            Id INT AUTO_INCREMENT PRIMARY KEY,
            Name VARCHAR(255) NOT NULL UNIQUE,
            AppliedAt DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3))
        )
        """;

    public string InsertMigration => """
        INSERT INTO ExCollabMigrations (Name, AppliedAt) VALUES (@name, @appliedAt)
        """;

    public async Task<MigrationLock> AcquireLockAsync(DbDataSource dataSource)
    {
        var connection = await dataSource.OpenConnectionAsync();

        try
        {
            // GET_LOCK is held by this session until RELEASE_LOCK or disconnect
            var acquired = await connection.ExecuteScalarAsync<int>(
                "SELECT GET_LOCK(@name, @timeout);",
                new { name = LOCK_NAME, timeout = LOCK_TIMEOUT_SECONDS });

            if (acquired != 1)
            {
                throw new InvalidOperationException("Timed out after " +
                    $"{LOCK_TIMEOUT_SECONDS}s waiting for the migration lock.");
            }

            return new MigrationLock(
                connection,
                () => connection.ExecuteAsync("SELECT RELEASE_LOCK(@name);", new { name = LOCK_NAME }));
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
