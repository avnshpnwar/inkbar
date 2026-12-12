namespace ExCollab.Tests.Infra.Repositories;

public sealed class BoardRepositoryTests : IAsyncLifetime, IDisposable
{
    private readonly SqliteTestDatabase database = new();

    private BoardRepository repository = null!;

    public async Task InitializeAsync()
    {
        await database.MigrateAsync();

        repository = database.CreateRepository();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => database.Dispose();

    [Fact]
    public Task CreatedBoardRoundTripsInUtcAsync() =>
        BoardRepositoryScenarios.CreatedBoardRoundTripsInUtcAsync(repository);

    [Fact]
    public Task ElementDataRoundTripsByteForByteAsync() =>
        BoardRepositoryScenarios.ElementDataRoundTripsByteForByteAsync(repository);

    [Fact]
    public Task HigherVersionReplacesElementAsync() =>
        BoardRepositoryScenarios.HigherVersionReplacesElementAsync(repository);

    [Fact]
    public Task LowerVersionIsIgnoredAsync() => BoardRepositoryScenarios.LowerVersionIsIgnoredAsync(repository);

    [Fact]
    public Task EqualVersionLowerNonceWinsAsync() =>
        BoardRepositoryScenarios.EqualVersionLowerNonceWinsAsync(repository);

    [Fact]
    public Task EqualVersionHigherNonceIsIgnoredAsync() =>
        BoardRepositoryScenarios.EqualVersionHigherNonceIsIgnoredAsync(repository);

    [Fact]
    public Task ElementIdsAreCaseSensitiveAsync() =>
        BoardRepositoryScenarios.ElementIdsAreCaseSensitiveAsync(repository);

    [Fact]
    public Task SearchRequiresTheStartOfEveryWordAsync() =>
        BoardRepositoryScenarios.SearchRequiresTheStartOfEveryWordAsync(repository);

    [Fact]
    public async Task UnknownBoardIsNullAndCannotBeUpdatedAsync()
    {
        var unknownId = Guid.CreateVersion7();

        Assert.Null(await repository.GetBoardAsync(unknownId, CancellationToken.None));

        Assert.False(await repository.UpdateBoardAsync(unknownId, "Name", true, T0, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateRenamesChangesSearchFlagAndRecordsActivityAsync()
    {
        var board = await CreateBoardAsync(repository, "Old Name");

        var now = T0.AddMinutes(5);

        Assert.True(await repository.UpdateBoardAsync(board.Id, "Fresh Name", true, now, CancellationToken.None));

        var stored = await repository.GetBoardAsync(board.Id, CancellationToken.None);

        Assert.Equal("Fresh Name", stored!.Name);

        Assert.Equal(now, stored.LastActivityAt);

        Assert.Equal(T0, stored.UpdatedAt);

        Assert.Empty(await SearchNamesAsync(repository, "old"));

        Assert.Equal(["Fresh Name"], await SearchNamesAsync(repository, "fresh"));

        await repository.UpdateBoardAsync(board.Id, "Fresh Name", false, now, CancellationToken.None);

        Assert.Empty(await SearchNamesAsync(repository, "fresh"));
    }

    [Fact]
    public async Task TouchActivityWritesOnlyWhenTheStoredValueIsStaleAsync()
    {
        var board = await CreateBoardAsync(repository);

        var soon = T0.AddMinutes(30);

        Assert.False(await repository.TouchActivityAsync(board.Id, soon, soon.AddHours(-1), CancellationToken.None));

        var later = T0.AddHours(2);

        Assert.True(await repository.TouchActivityAsync(board.Id, later, later.AddHours(-1), CancellationToken.None));

        var stored = await repository.GetBoardAsync(board.Id, CancellationToken.None);

        Assert.Equal(later, stored!.LastActivityAt);
    }

    [Fact]
    public async Task SavingElementsRecordsContentChangeAndActivityAsync()
    {
        var board = await CreateBoardAsync(repository);

        var now = T0.AddMinutes(10);

        await repository.SaveElementsAsync(board.Id, [Element("e1", 1, 1)], now, CancellationToken.None);

        var stored = await repository.GetBoardAsync(board.Id, CancellationToken.None);

        Assert.Equal(now, stored!.UpdatedAt);

        Assert.Equal(now, stored.LastActivityAt);
    }

    [Fact]
    public async Task DeletingABoardCascadesToItsElementsAsync()
    {
        var board = await CreateBoardAsync(repository);

        await repository.SaveElementsAsync(board.Id, [Element("e1", 1, 1)], T0, CancellationToken.None);

        await database.ExecuteAsync($"DELETE FROM Boards WHERE Id = '{board.Id}'");

        Assert.Equal(0, await database.CountAsync("BoardElements"));
    }

    [Theory]
    [InlineData("and")]
    [InlineData("NEAR")]
    [InlineData("or")]
    public async Task FtsOperatorWordsAreSearchedAsPlainWordsAsync(string word)
    {
        await CreateBoardAsync(repository, $"Rock {word} Roll");

        Assert.Equal([$"Rock {word} Roll"], await SearchNamesAsync(repository, word));
    }

    [Fact]
    public async Task SearchPagesWithOffsetAndLimitAsync()
    {
        foreach (var name in new[] { "Design One", "Design Two", "Design Three" })
        {
            await CreateBoardAsync(repository, name);
        }

        var firstPage = await repository.SearchBoardsAsync(["design"], 0, 2, CancellationToken.None);

        var secondPage = await repository.SearchBoardsAsync(["design"], 2, 2, CancellationToken.None);

        Assert.Equal(2, firstPage.Count);

        Assert.Single(secondPage);

        Assert.DoesNotContain(secondPage[0].Id, firstPage.Select(b => b.Id));
    }

    [Fact]
    public async Task SaveRetriesWhenTheDatabaseIsBusyAsync()
    {
        var board = await CreateBoardAsync(repository);

        FlakyDataSource flaky = new(database.DataSource, new SqliteException("database is locked", 5), failures: 1);

        await database
            .CreateRepository(flaky)
            .SaveElementsAsync(board.Id, [Element("e1", 1, 1)], T0, CancellationToken.None);

        Assert.Equal(2, flaky.Attempts);

        Assert.Single(await repository.GetElementsAsync(board.Id, CancellationToken.None));
    }

    [Fact]
    public async Task SaveDoesNotRetryOtherErrorsAsync()
    {
        FlakyDataSource flaky = new(database.DataSource, new SqliteException("SQL logic error", 1), failures: 1);

        await Assert.ThrowsAsync<SqliteException>(() => database
            .CreateRepository(flaky)
            .SaveElementsAsync(Guid.CreateVersion7(), [Element("e1", 1, 1)], T0, CancellationToken.None));

        Assert.Equal(1, flaky.Attempts);
    }

    [Fact]
    public async Task SavingNoElementsDoesNotTouchTheDatabaseAsync()
    {
        FlakyDataSource flaky = new(database.DataSource, new SqliteException("unused", 1), failures: 0);

        await database
            .CreateRepository(flaky)
            .SaveElementsAsync(Guid.CreateVersion7(), [], T0, CancellationToken.None);

        Assert.Equal(0, flaky.Attempts);
    }
}
