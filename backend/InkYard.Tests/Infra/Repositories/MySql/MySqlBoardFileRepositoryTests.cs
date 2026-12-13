namespace InkYard.Tests.Infra.Repositories.MySql;

// runs only when INKYARD_TEST_MYSQL is set; skipped otherwise
public sealed class MySqlBoardFileRepositoryTests : IAsyncLifetime
{
    private MySqlTestDatabase database = null!;

    private BoardRepository boardRepository = null!;

    private BoardFileRepository fileRepository = null!;

    public async Task InitializeAsync()
    {
        if (!MySqlTestDatabase.IsConfigured)
            return;

        database = await MySqlTestDatabase.CreateAsync();

        await database.MigrateAsync();

        boardRepository = database.CreateRepository();

        fileRepository = database.CreateFileRepository();
    }

    public async Task DisposeAsync()
    {
        if (database != null)
        {
            await database.DisposeAsync();
        }
    }

    [MySqlFact]
    public Task FileRoundTripsInUtcAsync() =>
        BoardFileRepositoryScenarios.FileRoundTripsInUtcAsync(boardRepository, fileRepository);

    [MySqlFact]
    public Task DuplicateFileKeepsTheFirstAsync() =>
        BoardFileRepositoryScenarios.DuplicateFileKeepsTheFirstAsync(boardRepository, fileRepository);

    [MySqlFact]
    public Task FileIdsAreCaseSensitiveAsync() =>
        BoardFileRepositoryScenarios.FileIdsAreCaseSensitiveAsync(boardRepository, fileRepository);

    [MySqlFact]
    public Task CopyTakesOnlyTheFilesItsElementsUseAsync() =>
        BoardFileRepositoryScenarios.CopyTakesOnlyTheFilesItsElementsUseAsync(boardRepository, fileRepository);

    [MySqlFact]
    public Task TotalFileBytesCountsOnlyTheBoardAsync() =>
        BoardFileRepositoryScenarios.TotalFileBytesCountsOnlyTheBoardAsync(boardRepository, fileRepository);
}
