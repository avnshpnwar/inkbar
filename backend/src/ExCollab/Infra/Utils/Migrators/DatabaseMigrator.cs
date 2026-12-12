namespace ExCollab.Infra.Utils.Migrators;

[DapperAot]
public class DatabaseMigrator(
    ILogger<DatabaseMigrator> logger,
    TimeProvider timeProvider,
    DbDataSource dataSource,
    IMigrationDialect migrationDialect)
{
    private static readonly string migrationsRoot = Path.Combine(AppContext.BaseDirectory, "Infra/Migrations");

    public async Task MigrateAsync()
    {
        EnsureMigrationFoldersMatch();

        logger.LogInformation("Waiting for migration lock...");

        await using var migrationLock = await migrationDialect.AcquireLockAsync(dataSource);

        logger.LogInformation("Migration lock acquired; starting migration");

        await using var connection = await dataSource.OpenConnectionAsync();

        await connection.ExecuteAsync(migrationDialect.CreateMigrationsTable);

        var appliedMigrations = await GetAppliedMigrationsAsync(connection);

        foreach (var file in GetMigrationFiles())
        {
            var migrationName = Path.GetFileNameWithoutExtension(file);

            if (appliedMigrations.Contains(migrationName))
                continue;

            await ApplyMigrationAsync(connection, file, migrationName);

            logger.LogInformation("Applied migration {MigrationName}", migrationName);
        }

        logger.LogInformation("Migrations completed.");
    }

    private async Task ApplyMigrationAsync(
        DbConnection connection,
        string file,
        string migrationName)
    {
        var sqlScript = await File.ReadAllTextAsync(file);

        var statements = sqlScript.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            foreach (var statement in statements)
            {
                await connection.ExecuteAsync(statement, transaction: transaction);
            }

            var appliedAt = timeProvider.GetUtcNow().UtcDateTime;

            await connection.ExecuteAsync(
                migrationDialect.InsertMigration,
                new { name = migrationName, appliedAt },
                transaction);

            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Migration {MigrationName} failed. Rolling back.", migrationName);

            await transaction.RollbackAsync();
            throw;
        }
    }

    private static async Task<HashSet<string>> GetAppliedMigrationsAsync(DbConnection connection)
    {
        var names = await connection.QueryAsync<string>("SELECT Name FROM ExCollabMigrations");

        return new HashSet<string>(names, StringComparer.Ordinal);
    }

    // every database folder must hold the same migration file names, so a
    // migration added for one database but forgotten for another fails fast
    private static void EnsureMigrationFoldersMatch()
    {
        if (!Directory.Exists(migrationsRoot))
            return;

        var folders = new DirectoryInfo(migrationsRoot).GetDirectories();

        var allNames = folders
            .SelectMany(folder => folder.GetFiles("*.sql"))
            .Select(file => file.Name)
            .ToHashSet(StringComparer.Ordinal);

        List<string> problems = [];

        foreach (var folder in folders)
        {
            var folderNames = folder
                .GetFiles("*.sql")
                .Select(file => file.Name);

            var missingNames = allNames
                .Except(folderNames)
                .Order(StringComparer.Ordinal)
                .ToList();

            if (missingNames.Count > 0)
            {
                problems.Add($"{folder.Name} is missing {string.Join(", ", missingNames)}");
            }
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Migration folders differ: " + string.Join("; ", problems));
        }
    }

    private List<string> GetMigrationFiles()
    {
        var migrationsPath = Path.Combine(migrationsRoot, migrationDialect.FolderName);

        if (!Directory.Exists(migrationsPath))
        {
            logger.LogError("Unable to find migration folder: {Path}", migrationsPath);

            return [];
        }

        return [.. Directory
            .GetFiles(migrationsPath, "*.sql")
            .OrderBy(f => f, StringComparer.Ordinal)];
    }
}
