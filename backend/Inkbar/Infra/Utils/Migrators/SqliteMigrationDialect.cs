namespace Inkbar.Infra.Utils.Migrators;

public sealed class SqliteMigrationDialect : IMigrationDialect
{
    public string FolderName => "Sqlite";

    public string CreateMigrationsTable => """
        CREATE TABLE IF NOT EXISTS InkbarMigrations (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name VARCHAR(255) NOT NULL UNIQUE,
            AppliedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
        )
        """;

    public string InsertMigration => """
        INSERT INTO InkbarMigrations (Name, AppliedAt) VALUES (@name, @appliedAt)
        """;

    // a single-file database is migrated by one process, no lock needed
    public Task<MigrationLock> AcquireLockAsync(DbDataSource dataSource)
    {
        return Task.FromResult(new MigrationLock());
    }
}
