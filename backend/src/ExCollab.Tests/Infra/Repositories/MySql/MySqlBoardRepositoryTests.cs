namespace ExCollab.Tests.Infra.Repositories.MySql;

// runs only when EXCOLLAB_TEST_MYSQL is set; skipped otherwise
public sealed class MySqlBoardRepositoryTests : IAsyncLifetime
{
    private MySqlTestDatabase database = null!;

    private BoardRepository repository = null!;

    public async Task InitializeAsync()
    {
        if (!MySqlTestDatabase.IsConfigured)
            return;

        database = await MySqlTestDatabase.CreateAsync();

        await database.MigrateAsync();

        repository = database.CreateRepository();
    }

    public async Task DisposeAsync()
    {
        if (database != null)
        {
            await database.DisposeAsync();
        }
    }

    [MySqlFact]
    public async Task MigratingTwiceAppliesEachFileOnceAsync()
    {
        await database.MigrateAsync();

        var migrationsPath = Path.Combine(AppContext.BaseDirectory, "Infra/Migrations/MySql");

        var migrationFiles = Directory.GetFiles(migrationsPath, "*.sql");

        Assert.Equal(migrationFiles.Length, await database.CountAsync("ExCollabMigrations"));
    }

    [MySqlFact]
    public Task CreatedBoardRoundTripsInUtcAsync() =>
        BoardRepositoryScenarios.CreatedBoardRoundTripsInUtcAsync(repository);

    [MySqlFact]
    public Task ElementDataRoundTripsByteForByteAsync() =>
        BoardRepositoryScenarios.ElementDataRoundTripsByteForByteAsync(repository);

    [MySqlFact]
    public Task HigherVersionReplacesElementAsync() =>
        BoardRepositoryScenarios.HigherVersionReplacesElementAsync(repository);

    [MySqlFact]
    public Task LowerVersionIsIgnoredAsync() => BoardRepositoryScenarios.LowerVersionIsIgnoredAsync(repository);

    [MySqlFact]
    public Task EqualVersionLowerNonceWinsAsync() =>
        BoardRepositoryScenarios.EqualVersionLowerNonceWinsAsync(repository);

    [MySqlFact]
    public Task EqualVersionHigherNonceIsIgnoredAsync() =>
        BoardRepositoryScenarios.EqualVersionHigherNonceIsIgnoredAsync(repository);

    [MySqlFact]
    public Task ElementIdsAreCaseSensitiveAsync() =>
        BoardRepositoryScenarios.ElementIdsAreCaseSensitiveAsync(repository);

    [MySqlFact]
    public Task SearchRequiresTheStartOfEveryWordAsync() =>
        BoardRepositoryScenarios.SearchRequiresTheStartOfEveryWordAsync(repository);

    // MySQL defaults: stopwords and words under 3 characters are not indexed
    [MySqlFact]
    public async Task SearchIgnoresStopwordsAndShortWordsAsync()
    {
        await CreateBoardAsync(repository, "Revenge of the Sith");

        await CreateBoardAsync(repository, "AI Roadmap");

        await CreateBoardAsync(repository, "Office Layout");

        Assert.Equal(["Revenge of the Sith"], await SearchNamesAsync(repository, "revenge", "of", "sith"));

        Assert.Equal(["Revenge of the Sith"], await SearchNamesAsync(repository, "revenge", "of", "the", "s"));

        Assert.Equal(["Office Layout"], await SearchNamesAsync(repository, "of"));

        Assert.Equal(["AI Roadmap"], await SearchNamesAsync(repository, "ai", "ro"));

        Assert.Empty(await SearchNamesAsync(repository, "of", "the"));

        Assert.Empty(await SearchNamesAsync(repository, "ai"));

        Assert.Equal(["AI Roadmap"], await SearchNamesAsync(repository, "roadmap"));
    }
}
