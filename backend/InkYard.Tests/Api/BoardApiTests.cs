namespace InkYard.Tests.Api;

public sealed class BoardApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    public static readonly TheoryData<string> INVALID_NAME_BODIES =
    [
        "{}",
        """{"name":null}""",
        """{"name":"   "}""",
        $$"""{"name":"{{new string('a', 101)}}"}"""
    ];

    private readonly HttpClient client = factory.CreateClient();

    // a word no other test uses, so search results hold only this test's boards
    private readonly string tag = $"t{Guid.NewGuid():n}"[..12];

    [Fact]
    public async Task CreatedBoardCanBeReadWithUtcTimestampsAsync()
    {
        var response = await client.PostAsJsonAsync("/api/boards", new { name = "  Sprint planning  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var boardId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Assert.Equal($"/api/boards/{boardId}", response.Headers.Location?.OriginalString);

        Assert.Equal(7, boardId.Version);

        var board = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{boardId}");

        Assert.Equal("Sprint planning", board.GetProperty("name").GetString());

        Assert.True(board.GetProperty("isSearchable").GetBoolean());

        Assert.Matches("(Z|\\+00:00)$", board.GetProperty("createdAt").GetString());

        Assert.Matches("(Z|\\+00:00)$", board.GetProperty("updatedAt").GetString());
    }

    [Theory]
    [MemberData(nameof(INVALID_NAME_BODIES))]
    public async Task CreateWithInvalidNameIsRejectedAsync(string body)
    {
        using StringContent content = new(body, Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/boards", content);

        await AssertValidationErrorAsync(response, "name");
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("PATCH", "")]
    [InlineData("DELETE", "")]
    [InlineData("POST", "/copy")]
    [InlineData("GET", "/scene")]
    [InlineData("GET", "/files/file-1")]
    [InlineData("PUT", "/files/file-1")]
    [InlineData("GET", "/snapshots")]
    [InlineData("POST", "/snapshots/019b0000-0000-7000-8000-000000000000/restore")]
    public async Task UnknownBoardIsNotFoundOnEveryEndpointAsync(string method, string path)
    {
        using HttpRequestMessage request = new(new HttpMethod(method), $"/api/boards/{Guid.CreateVersion7()}{path}");

        if (method == "PATCH" || path == "/copy")
        {
            request.Content = JsonContent.Create(new { name = "Renamed" });
        }
        else if (method == "PUT")
        {
            request.Content = PngContent([1, 2, 3]);
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateChangesOnlyTheGivenPropertiesAsync()
    {
        var boardId = await CreateBoardAsync("Old name");

        var renamed = await PatchAsync(boardId, new { name = "New name" });

        Assert.Equal("New name", renamed.GetProperty("name").GetString());

        Assert.True(renamed.GetProperty("isSearchable").GetBoolean());

        var hidden = await PatchAsync(boardId, new { isSearchable = false });

        Assert.Equal("New name", hidden.GetProperty("name").GetString());

        Assert.False(hidden.GetProperty("isSearchable").GetBoolean());

        var stored = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{boardId}");

        Assert.Equal("New name", stored.GetProperty("name").GetString());

        Assert.False(stored.GetProperty("isSearchable").GetBoolean());
    }

    [Fact]
    public async Task UpdateNeedsSomethingToChangeAsync()
    {
        var boardId = await CreateBoardAsync("Board");

        var empty = await client.PatchAsJsonAsync($"/api/boards/{boardId}", new { });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        var blankName = await client.PatchAsJsonAsync($"/api/boards/{boardId}", new { name = " " });

        await AssertValidationErrorAsync(blankName, "name");
    }

    [Fact]
    public async Task SearchRequiresTheStartOfEveryWordOfSearchableBoardsAsync()
    {
        var sithId = await CreateBoardAsync($"Revenge of the Sith {tag}");

        await CreateBoardAsync($"Return of the Jedi {tag}");

        await CreateBoardAsync($"Revenge Sith hidden {tag}", isSearchable: false);

        Assert.Equal([sithId], await SearchAsync($"revenge sith {tag}"));

        Assert.Equal([sithId], await SearchAsync($"+Revenge -SITH {tag}"));

        Assert.Equal([sithId], await SearchAsync($"si {tag}"));

        Assert.Empty(await SearchAsync($"ith {tag}"));

        Assert.Empty(await SearchAsync($"revenge jedi {tag}"));

        Assert.Empty(await SearchAsync($"hidden {tag}"));
    }

    [Fact]
    public async Task SearchFindsOnlyTheNewNameAfterRenameAsync()
    {
        var boardId = await CreateBoardAsync($"Alpha {tag}");

        await PatchAsync(boardId, new { name = $"Omega {tag}" });

        Assert.Empty(await SearchAsync($"alpha {tag}"));

        Assert.Equal([boardId], await SearchAsync($"omega {tag}"));
    }

    [Fact]
    public async Task SearchPagesResultsAsync()
    {
        for (var i = 0; i < 3; i++)
        {
            await CreateBoardAsync($"Design {tag} {i}");
        }

        var firstPage = await client.GetFromJsonAsync<JsonElement>($"/api/boards/search?q={tag}&pageSize=2");

        Assert.Equal(2, firstPage.GetProperty("items").GetArrayLength());

        Assert.Equal(1, firstPage.GetProperty("page").GetInt32());

        Assert.Equal(2, firstPage.GetProperty("pageSize").GetInt32());

        var secondPage = await client.GetFromJsonAsync<JsonElement>($"/api/boards/search?q={tag}&page=2&pageSize=2");

        var item = Assert.Single(secondPage.GetProperty("items").EnumerateArray());

        Assert.StartsWith($"Design {tag}", item.GetProperty("name").GetString());

        Assert.Matches("(Z|\\+00:00)$", item.GetProperty("updatedAt").GetString());
    }

    [Theory]
    [InlineData("", "q")]
    [InlineData("q=", "q")]
    [InlineData("q=%2B%20-%20*", "q")]
    [InlineData("q=board&page=0", "page")]
    [InlineData("q=board&pageSize=51", "pageSize")]
    public async Task SearchWithInvalidInputIsRejectedAsync(string queryString, string key)
    {
        var response = await client.GetAsync($"/api/boards/search?{queryString}");

        await AssertValidationErrorAsync(response, key);
    }

    [Fact]
    public async Task CopyHasTheDrawingAsItIsNowAsync()
    {
        const string image = """{"id":"img","version":3,"versionNonce":1, "fileId":"f1","x":1.50}""";

        const string unsaved = """{"id":"new","version":1,"versionNonce":4}""";

        var boardId = await CreateBoardAsync("Original");

        await client.PutAsync($"/api/boards/{boardId}/files/f1", PngContent([1, 2, 3]));

        await SaveElementsAsync(
            factory,
            boardId,
            [image, """{"id":"gone","version":2,"versionNonce":1,"isDeleted":true}"""]);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        // the server has it, the database does not
        await ann.PushAsync(unsaved);

        var response = await client.PostAsJsonAsync(
            $"/api/boards/{boardId}/copy",
            new { name = "  Private copy ", isSearchable = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var newBoardId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Assert.NotEqual(boardId, newBoardId);

        Assert.Equal($"/api/boards/{newBoardId}", response.Headers.Location?.OriginalString);

        var newBoard = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{newBoardId}");

        Assert.Equal("Private copy", newBoard.GetProperty("name").GetString());

        Assert.False(newBoard.GetProperty("isSearchable").GetBoolean());

        var scene = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{newBoardId}/scene");

        var elements = scene
            .GetProperty("elements")
            .EnumerateArray()
            .Select(e => e.GetRawText())
            .Order(StringComparer.Ordinal);

        Assert.Equal([image, unsaved], elements);

        Assert.Equal([1, 2, 3], await client.GetByteArrayAsync($"/api/boards/{newBoardId}/files/f1"));
    }

    [Fact]
    public async Task DeletedBoardCannotBeReachedInAnyWayAsync()
    {
        var boardId = await CreateBoardAsync($"Secret {tag}");

        await client.PutAsync($"/api/boards/{boardId}/files/f1", PngContent([1, 2, 3]));

        // in memory, as it is while people are on the board
        await client.GetAsync($"/api/boards/{boardId}/scene");

        var response = await client.DeleteAsync($"/api/boards/{boardId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        foreach (var path in (string[])["", "/scene", "/files/f1", "/snapshots"])
        {
            var result = await client.GetAsync($"/api/boards/{boardId}{path}");

            Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        }

        var copy = await client.PostAsJsonAsync($"/api/boards/{boardId}/copy", new { name = "Copy" });

        Assert.Equal(HttpStatusCode.NotFound, copy.StatusCode);

        Assert.Empty(await SearchAsync(tag));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            HubClient.ConnectAsync(factory, $"?boardId={boardId}"));

        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
    }

    [Fact]
    public async Task CopyNeedsANameAsync()
    {
        var boardId = await CreateBoardAsync("Original");

        var response = await client.PostAsJsonAsync($"/api/boards/{boardId}/copy", new { name = " " });

        await AssertValidationErrorAsync(response, "name");
    }

    [Fact]
    public async Task SceneOfNewBoardIsEmptyAsync()
    {
        var boardId = await CreateBoardAsync("Empty");

        var scene = await client.GetFromJsonAsync<JsonElement>($"/api/boards/{boardId}/scene");

        Assert.NotEqual(Guid.Empty, scene.GetProperty("epoch").GetGuid());

        Assert.Equal(0, scene.GetProperty("seq").GetInt64());

        Assert.Equal(0, scene.GetProperty("elements").GetArrayLength());
    }

    [Fact]
    public async Task SceneStreamsStoredElementsUnchangedAsync()
    {
        var boardId = await CreateBoardAsync("Stored");

        string[] stored =
        [
            """{"id":"a", "version":2,"versionNonce":5, "custom":{"nested":[1, 2.50, "é"]}}""",
            """{"id":"b","version":1,"versionNonce":9,"isDeleted":true}""",
            """{"id":"img","version":3,"versionNonce":1,"fileId":"f1","unknown":null}"""
        ];

        await SaveElementsAsync(factory, boardId, stored);

        var response = await client.GetAsync($"/api/boards/{boardId}/scene");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var scene = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        var elements = scene.RootElement
            .GetProperty("elements")
            .EnumerateArray()
            .Select(e => e.GetRawText())
            .Order(StringComparer.Ordinal);

        Assert.Equal(stored.Order(StringComparer.Ordinal), elements);
    }

    [Fact]
    public async Task SceneIsRefusedWhenTheMemoryBudgetIsFullAsync()
    {
        using var tightFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Residency:MaxResidentBytes", "1"));

        var tightClient = tightFactory.CreateClient();

        var response = await tightClient.PostAsJsonAsync("/api/boards", new { name = "Too big" });

        var boardId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        await SaveElementsAsync(tightFactory, boardId, ["""{"id":"a","version":1,"versionNonce":1}"""]);

        var scene = await tightClient.GetAsync($"/api/boards/{boardId}/scene");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, scene.StatusCode);
    }

    internal static ByteArrayContent PngContent(byte[] data)
    {
        ByteArrayContent content = new(data);

        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");

        return content;
    }

    internal static async Task AssertValidationErrorAsync(HttpResponseMessage response, string key)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(problem.GetProperty("errors").TryGetProperty(key, out _), $"no error for '{key}'");
    }

    internal static async Task SaveElementsAsync(
        WebApplicationFactory<Program> host,
        Guid boardId,
        IEnumerable<string> elements)
    {
        var repository = host.Services.GetRequiredService<IBoardRepository>();

        List<ElementEntry> entries = [];

        foreach (var json in elements)
        {
            var entry = Assert.IsType<ElementEntry>(ElementReader.Read(Encoding.UTF8.GetBytes(json), 1024).Value);

            entries.Add(entry);
        }

        await repository.SaveElementsAsync(boardId, entries, T0, CancellationToken.None);
    }

    private async Task<Guid> CreateBoardAsync(string name, bool isSearchable = true)
    {
        var response = await client.PostAsJsonAsync("/api/boards", new { name, isSearchable });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();

        return created.GetProperty("id").GetGuid();
    }

    private async Task<JsonElement> PatchAsync<TBody>(Guid boardId, TBody body)
    {
        var response = await client.PatchAsJsonAsync($"/api/boards/{boardId}", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<List<Guid>> SearchAsync(string query)
    {
        var result = await client.GetFromJsonAsync<JsonElement>(
            $"/api/boards/search?q={Uri.EscapeDataString(query)}");

        return [.. result
            .GetProperty("items")
            .EnumerateArray()
            .Select(i => i.GetProperty("id").GetGuid())];
    }
}
