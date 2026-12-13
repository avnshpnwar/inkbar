namespace InkYard.Tests.Infra.Repositories.MySql;

// runs only when INKYARD_TEST_MYSQL is set; skipped otherwise
public sealed class MySqlMaintenanceRepositoryTests : IAsyncLifetime
{
    private MySqlTestDatabase database = null!;

    private MaintenanceScenarios scenarios = null!;

    public async Task InitializeAsync()
    {
        if (!MySqlTestDatabase.IsConfigured)
            return;

        database = await MySqlTestDatabase.CreateAsync();

        await database.MigrateAsync();

        scenarios = new MaintenanceScenarios(
            database.CreateRepository(),
            database.CreateFileRepository(),
            database.CreateSnapshotRepository());
    }

    public async Task DisposeAsync()
    {
        if (database != null)
        {
            await database.DisposeAsync();
        }
    }

    [MySqlFact]
    public Task BoardIsDueUntilASnapshotIsNewerThanItsLastChangeAsync() =>
        scenarios.BoardIsDueUntilASnapshotIsNewerThanItsLastChangeAsync();

    [MySqlFact]
    public Task SnapshotRoundTripsAndIsListedNewestFirstAsync() =>
        scenarios.SnapshotRoundTripsAndIsListedNewestFirstAsync();

    [MySqlFact]
    public Task OnlyBoardsWithTooManySnapshotsAreListedAsync() =>
        scenarios.OnlyBoardsWithTooManySnapshotsAreListedAsync();

    [MySqlFact]
    public Task RestoreCopiesElementsAndFilesIntoANewBoardAsync() =>
        scenarios.RestoreCopiesElementsAndFilesIntoANewBoardAsync();

    [MySqlFact]
    public Task OnlyOldTombstonesAreDeletedInBatchesAsync() => scenarios.OnlyOldTombstonesAreDeletedInBatchesAsync();

    [MySqlFact]
    public Task OnlyOldFilesThatNothingUsesAreDeletedAsync() => scenarios.OnlyOldFilesThatNothingUsesAreDeletedAsync();

    [MySqlFact]
    public Task StaleBoardIsDeletedWithEverythingItOwnsAsync() =>
        scenarios.StaleBoardIsDeletedWithEverythingItOwnsAsync();

    [MySqlFact]
    public Task DeletedBoardIsHiddenUntilItIsRemovedAsync() =>
        scenarios.DeletedBoardIsHiddenUntilItIsRemovedAsync();

    [MySqlFact]
    public Task PagesContinueAfterTheLastIdAsync() => scenarios.PagesContinueAfterTheLastIdAsync();
}
