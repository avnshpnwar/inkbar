namespace InkYard.Tests.Infra.Repositories;

public sealed class MaintenanceRepositoryTests : IAsyncLifetime, IDisposable
{
    private readonly SqliteTestDatabase database = new();

    private MaintenanceScenarios scenarios = null!;

    public async Task InitializeAsync()
    {
        await database.MigrateAsync();

        scenarios = new MaintenanceScenarios(
            database.CreateRepository(),
            database.CreateFileRepository(),
            database.CreateSnapshotRepository());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => database.Dispose();

    [Fact]
    public Task BoardIsDueUntilASnapshotIsNewerThanItsLastChangeAsync() =>
        scenarios.BoardIsDueUntilASnapshotIsNewerThanItsLastChangeAsync();

    [Fact]
    public Task SnapshotRoundTripsAndIsListedNewestFirstAsync() =>
        scenarios.SnapshotRoundTripsAndIsListedNewestFirstAsync();

    [Fact]
    public Task OnlyBoardsWithTooManySnapshotsAreListedAsync() =>
        scenarios.OnlyBoardsWithTooManySnapshotsAreListedAsync();

    [Fact]
    public Task RestoreCopiesElementsAndFilesIntoANewBoardAsync() =>
        scenarios.RestoreCopiesElementsAndFilesIntoANewBoardAsync();

    [Fact]
    public Task OnlyOldTombstonesAreDeletedInBatchesAsync() => scenarios.OnlyOldTombstonesAreDeletedInBatchesAsync();

    [Fact]
    public Task OnlyOldFilesThatNothingUsesAreDeletedAsync() => scenarios.OnlyOldFilesThatNothingUsesAreDeletedAsync();

    [Fact]
    public Task StaleBoardIsDeletedWithEverythingItOwnsAsync() =>
        scenarios.StaleBoardIsDeletedWithEverythingItOwnsAsync();

    [Fact]
    public Task DeletedBoardIsHiddenUntilItIsRemovedAsync() =>
        scenarios.DeletedBoardIsHiddenUntilItIsRemovedAsync();

    [Fact]
    public Task PagesContinueAfterTheLastIdAsync() => scenarios.PagesContinueAfterTheLastIdAsync();
}
