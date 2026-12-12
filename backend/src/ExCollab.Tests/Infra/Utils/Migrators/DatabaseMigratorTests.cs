namespace ExCollab.Tests.Infra.Utils.Migrators;

public sealed class DatabaseMigratorTests
{
    // also fails when the MySql and Sqlite folders hold different files
    [Fact]
    public async Task MigratingTwiceAppliesEachFileOnceAndKeepsDataAsync()
    {
        using SqliteTestDatabase database = new();

        await database.MigrateAsync();

        await database.ExecuteAsync("INSERT INTO Boards (Id, Name) VALUES ('b1', 'Board')");

        await database.MigrateAsync();

        var migrationsPath = Path.Combine(AppContext.BaseDirectory, "Infra/Migrations/Sqlite");

        var migrationFiles = Directory.GetFiles(migrationsPath, "*.sql");

        Assert.NotEmpty(migrationFiles);

        Assert.Equal(migrationFiles.Length, await database.CountAsync("ExCollabMigrations"));

        Assert.Equal(1, await database.CountAsync("Boards"));
    }
}
