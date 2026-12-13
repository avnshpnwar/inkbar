namespace InkYard.Tests.Infra.Repositories;

public sealed class BoardFileRepositoryTests : IAsyncLifetime, IDisposable
{
    private readonly SqliteTestDatabase database = new();

    private BoardRepository boardRepository = null!;

    private BoardFileRepository fileRepository = null!;

    public async Task InitializeAsync()
    {
        await database.MigrateAsync();

        boardRepository = database.CreateRepository();

        fileRepository = database.CreateFileRepository();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => database.Dispose();

    [Fact]
    public Task FileRoundTripsInUtcAsync() =>
        BoardFileRepositoryScenarios.FileRoundTripsInUtcAsync(boardRepository, fileRepository);

    [Fact]
    public Task DuplicateFileKeepsTheFirstAsync() =>
        BoardFileRepositoryScenarios.DuplicateFileKeepsTheFirstAsync(boardRepository, fileRepository);

    [Fact]
    public Task FileIdsAreCaseSensitiveAsync() =>
        BoardFileRepositoryScenarios.FileIdsAreCaseSensitiveAsync(boardRepository, fileRepository);

    [Fact]
    public Task CopyTakesOnlyTheFilesItsElementsUseAsync() =>
        BoardFileRepositoryScenarios.CopyTakesOnlyTheFilesItsElementsUseAsync(boardRepository, fileRepository);

    [Fact]
    public Task TotalFileBytesCountsOnlyTheBoardAsync() =>
        BoardFileRepositoryScenarios.TotalFileBytesCountsOnlyTheBoardAsync(boardRepository, fileRepository);

    [Fact]
    public async Task FileOfUnknownBoardIsRejectedAsync()
    {
        var file = BoardFileRepositoryScenarios.NewFile(Guid.CreateVersion7(), "file-1");

        // a foreign key failure is not a duplicate, so it is not reported as one
        await Assert.ThrowsAsync<SqliteException>(() => fileRepository.InsertFileAsync(file, CancellationToken.None));
    }
}
