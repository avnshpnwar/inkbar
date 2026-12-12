namespace ExCollab.Infra.Utils.Migrators;

public interface IMigrationDialect
{
    string FolderName { get; }

    string CreateMigrationsTable { get; }

    string InsertMigration { get; }

    Task<MigrationLock> AcquireLockAsync(DbDataSource dataSource);
}
