namespace ExCollab.Tests.Api;

public sealed class SnapshotApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task SnapshotIsRestoredIntoANewBoardWithItsFilesAsync()
    {
        const string original = """{"id":"a","version":1,"versionNonce":5, "fileId":"f1","x":1.50}""";

        var boardId = await CreateBoardAsync("Moon base");

        await client.PutAsync($"/api/boards/{boardId}/files/f1", BoardApiTests.PngContent([1, 2, 3]));

        await BoardApiTests.SaveElementsAsync(factory, boardId, [original]);

        await TakeSnapshotAsync(boardId);

        await BoardApiTests.SaveElementsAsync(factory, boardId, ["""{"id":"a","version":2,"versionNonce":5,"x":9}"""]);

        var snapshots = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{boardId}/snapshots");

        Assert.Equal(1, snapshots.GetArrayLength());

        Assert.Equal(1, snapshots[0].GetProperty("elementCount").GetInt32());

        Assert.Equal(TimeSpan.Zero, snapshots[0].GetProperty("takenAt").GetDateTimeOffset().Offset);

        var snapshotId = snapshots[0].GetProperty("id").GetGuid();

        var response = await client.PostAsync($"/api/boards/{boardId}/snapshots/{snapshotId}/restore", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();

        var newBoardId = created.GetProperty("id").GetGuid();

        Assert.NotEqual(boardId, newBoardId);

        Assert.Equal($"/api/boards/{newBoardId}", response.Headers.Location?.OriginalString);

        var newBoard = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{newBoardId}");

        Assert.Equal("Moon base (restored)", newBoard.GetProperty("name").GetString());

        Assert.Equal([original], await GetElementsAsync(newBoardId));

        Assert.Equal([1, 2, 3], await client.GetByteArrayAsync($"/api/boards/{newBoardId}/files/f1"));

        // the original keeps its newer drawing
        Assert.Contains("\"version\":2", Assert.Single(await GetElementsAsync(boardId)));
    }

    [Fact]
    public async Task BoardWithoutSnapshotsHasAnEmptyListAsync()
    {
        var boardId = await CreateBoardAsync("New");

        Assert.Equal("[]", await client.GetStringAsync($"/api/boards/{boardId}/snapshots"));
    }

    [Fact]
    public async Task UnknownSnapshotOrOneOfAnotherBoardIsNotFoundAsync()
    {
        var boardId = await CreateBoardAsync("One");

        var otherBoardId = await CreateBoardAsync("Two");

        await TakeSnapshotAsync(otherBoardId);

        var snapshots = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{otherBoardId}/snapshots");

        var otherSnapshotId = snapshots[0].GetProperty("id").GetGuid();

        foreach (var snapshotId in (Guid[])[Guid.CreateVersion7(), otherSnapshotId])
        {
            var response = await client.PostAsync($"/api/boards/{boardId}/snapshots/{snapshotId}/restore", null);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    private Task TakeSnapshotAsync(Guid boardId)
    {
        return factory.Services
            .GetRequiredService<SnapshotService>()
            .TakeSnapshotAsync(boardId, CancellationToken.None);
    }

    private async Task<string[]> GetElementsAsync(Guid boardId)
    {
        var scene = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{boardId}/scene");

        return [.. scene
            .GetProperty("elements")
            .EnumerateArray()
            .Select(e => e.GetRawText())];
    }

    private async Task<Guid> CreateBoardAsync(string name)
    {
        var response = await client.PostAsJsonAsync("/api/boards", new { name });

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();

        return created.GetProperty("id").GetGuid();
    }
}
