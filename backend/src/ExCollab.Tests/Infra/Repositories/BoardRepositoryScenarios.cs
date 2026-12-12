namespace ExCollab.Tests.Infra.Repositories;

// behaviour every database must share; SQLite and MySQL tests run the same scenarios
public static class BoardRepositoryScenarios
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 20, 30, 123, TimeSpan.Zero);

    public static Board NewBoard(
        string name,
        bool isSearchable = true) => new()
    {
        Id = Guid.CreateVersion7(),
        Name = name,
        IsSearchable = isSearchable,
        CreatedAt = T0,
        UpdatedAt = T0,
        LastActivityAt = T0
    };

    public static ElementEntry Element(
        string id,
        int version,
        long versionNonce,
        string json = "{}",
        bool isDeleted = false,
        string? fileId = null)
    {
        return new(id, version, versionNonce, isDeleted, fileId, Encoding.UTF8.GetBytes(json));
    }

    public static BoardMember Member(string userId) => new(userId, $"c-{userId}", userId);

    public static async Task<Board> CreateBoardAsync(
        IBoardRepository repository,
        string name = "Board")
    {
        var board = NewBoard(name);

        await repository.CreateBoardAsync(board, CancellationToken.None);

        return board;
    }

    public static async Task CreatedBoardRoundTripsInUtcAsync(IBoardRepository repository)
    {
        var board = NewBoard("Revenge of the Sith — 星図", isSearchable: false);

        await repository.CreateBoardAsync(board, CancellationToken.None);

        var stored = await repository.GetBoardAsync(board.Id, CancellationToken.None);

        Assert.NotNull(stored);

        Assert.Equal(board.Name, stored.Name);

        Assert.False(stored.IsSearchable);

        Assert.Equal(T0, stored.CreatedAt);

        Assert.Equal(TimeSpan.Zero, stored.CreatedAt.Offset);

        Assert.Equal(T0, stored.LastActivityAt);
    }

    public static async Task ElementDataRoundTripsByteForByteAsync(IBoardRepository repository)
    {
        var board = await CreateBoardAsync(repository);

        // unusual spacing, unknown fields and non-ASCII text must come back untouched
        var element = Element("e1", 1, 7, """{ "id":"e1",  "text":"नमस्ते ✓", "future":{"x":[1,2]} }""");

        await repository.SaveElementsAsync(board.Id, [element], T0, CancellationToken.None);

        var stored = Assert.Single(await repository.GetElementsAsync(board.Id, CancellationToken.None));

        Assert.Equal(element.Data, stored.Data);

        Assert.Equal(element with { Data = stored.Data }, stored);
    }

    public static async Task HigherVersionReplacesElementAsync(IBoardRepository repository)
    {
        var stored = await SaveInOrderAsync(
            repository,
            Element("e1", 1, 500, "\"old\""),
            Element("e1", 2, 900, "\"new\"", isDeleted: true, fileId: "f1"));

        Assert.Equal(2, stored.Version);

        Assert.Equal(900, stored.VersionNonce);

        Assert.True(stored.IsDeleted);

        Assert.Equal("f1", stored.FileId);

        Assert.Equal("\"new\"", Encoding.UTF8.GetString(stored.Data));
    }

    public static async Task LowerVersionIsIgnoredAsync(IBoardRepository repository)
    {
        var stored = await SaveInOrderAsync(
            repository,
            Element("e1", 2, 900, "\"new\""),
            Element("e1", 1, 100, "\"old\""));

        Assert.Equal(2, stored.Version);

        Assert.Equal(900, stored.VersionNonce);

        Assert.Equal("\"new\"", Encoding.UTF8.GetString(stored.Data));
    }

    public static async Task EqualVersionLowerNonceWinsAsync(IBoardRepository repository)
    {
        var stored = await SaveInOrderAsync(
            repository,
            Element("e1", 3, 500, "\"first\""),
            Element("e1", 3, 100, "\"second\""));

        Assert.Equal(3, stored.Version);

        Assert.Equal(100, stored.VersionNonce);

        Assert.Equal("\"second\"", Encoding.UTF8.GetString(stored.Data));
    }

    public static async Task EqualVersionHigherNonceIsIgnoredAsync(IBoardRepository repository)
    {
        var stored = await SaveInOrderAsync(
            repository,
            Element("e1", 3, 100, "\"first\""),
            Element("e1", 3, 500, "\"second\""));

        Assert.Equal(100, stored.VersionNonce);

        Assert.Equal("\"first\"", Encoding.UTF8.GetString(stored.Data));
    }

    public static async Task ElementIdsAreCaseSensitiveAsync(IBoardRepository repository)
    {
        var board = await CreateBoardAsync(repository);

        await repository.SaveElementsAsync(
            board.Id,
            [Element("aB3x", 1, 1, "\"lower\""), Element("Ab3X", 1, 1, "\"upper\"")],
            T0,
            CancellationToken.None);

        var stored = await repository.GetElementsAsync(board.Id, CancellationToken.None);

        Assert.Equal(["Ab3X", "aB3x"], stored.Select(e => e.ElementId).Order(StringComparer.Ordinal));
    }

    public static async Task SearchRequiresTheStartOfEveryWordAsync(IBoardRepository repository)
    {
        await CreateBoardAsync(repository, "Revenge of the Sith");

        await CreateBoardAsync(repository, "Return of the Jedi");

        await CreateBoardAsync(repository, "Sith Lords");

        Assert.Equal(["Revenge of the Sith"], await SearchNamesAsync(repository, "revenge", "sith"));

        Assert.Equal(["Revenge of the Sith"], await SearchNamesAsync(repository, "SITH", "Revenge"));

        Assert.Equal(["Revenge of the Sith", "Sith Lords"], await SearchNamesAsync(repository, "sith"));

        Assert.Equal(["Revenge of the Sith", "Sith Lords"], await SearchNamesAsync(repository, "s"));

        Assert.Equal(["Revenge of the Sith"], await SearchNamesAsync(repository, "reve", "sit"));

        Assert.Empty(await SearchNamesAsync(repository, "ith"));

        Assert.Empty(await SearchNamesAsync(repository, "revenge", "jedi"));
    }

    public static async Task<string[]> SearchNamesAsync(
        IBoardRepository repository,
        params string[] words)
    {
        var boards = await repository.SearchBoardsAsync(words, 0, 50, CancellationToken.None);

        return [.. boards
            .Select(b => b.Name)
            .Order(StringComparer.Ordinal)];
    }

    private static async Task<ElementEntry> SaveInOrderAsync(
        IBoardRepository repository,
        params ElementEntry[] elements)
    {
        var board = await CreateBoardAsync(repository);

        foreach (var element in elements)
        {
            await repository.SaveElementsAsync(board.Id, [element], T0, CancellationToken.None);
        }

        return Assert.Single(await repository.GetElementsAsync(board.Id, CancellationToken.None));
    }
}
