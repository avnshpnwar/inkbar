namespace ExCollab.Tests.Api;

public sealed class BoardFileApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task UploadedFileIsServedWithImmutableCachingAsync()
    {
        var boardId = await CreateBoardAsync(client);

        byte[] data = [137, 80, 78, 71, 1, 2, 3];

        var upload = await client.PutAsync($"/api/boards/{boardId}/files/abc123", BoardApiTests.PngContent(data));

        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);

        Assert.Equal($"/api/boards/{boardId}/files/abc123", upload.Headers.Location?.OriginalString);

        var response = await client.GetAsync($"/api/boards/{boardId}/files/abc123");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(data, await response.Content.ReadAsByteArrayAsync());

        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);

        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());

        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));

        Assert.Contains("sandbox", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));

        Assert.NotNull(response.Headers.ETag);
    }

    [Fact]
    public async Task MatchingETagReturnsNotModifiedAsync()
    {
        var boardId = await CreateBoardAsync(client);

        await client.PutAsync($"/api/boards/{boardId}/files/f1", BoardApiTests.PngContent([1, 2, 3]));

        var first = await client.GetAsync($"/api/boards/{boardId}/files/f1");

        using HttpRequestMessage request = new(HttpMethod.Get, $"/api/boards/{boardId}/files/f1");

        request.Headers.IfNoneMatch.Add(first.Headers.ETag!);

        var second = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task ReuploadIsIdempotentAndKeepsTheFirstFileAsync()
    {
        var boardId = await CreateBoardAsync(client);

        var first = await client.PutAsync($"/api/boards/{boardId}/files/f1", BoardApiTests.PngContent([1, 2, 3]));

        var second = await client.PutAsync($"/api/boards/{boardId}/files/f1", BoardApiTests.PngContent([9, 9]));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        Assert.Equal([1, 2, 3], await client.GetByteArrayAsync($"/api/boards/{boardId}/files/f1"));
    }

    [Theory]
    [InlineData("text/html")]
    [InlineData("application/octet-stream")]
    [InlineData(null)]
    public async Task OtherMimeTypesAreUnsupportedAsync(string? mimeType)
    {
        var boardId = await CreateBoardAsync(client);

        ByteArrayContent content = new([1, 2, 3]);

        if (mimeType != null)
        {
            content.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
        }

        var response = await client.PutAsync($"/api/boards/{boardId}/files/f1", content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task EmptyFileOrInvalidFileIdIsRejectedAsync()
    {
        var boardId = await CreateBoardAsync(client);

        var empty = await client.PutAsync($"/api/boards/{boardId}/files/f1", BoardApiTests.PngContent([]));

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        var nonAscii = await client.PutAsync($"/api/boards/{boardId}/files/caf%C3%A9", BoardApiTests.PngContent([1]));

        await BoardApiTests.AssertValidationErrorAsync(nonAscii, "fileId");

        var tooLong = await client.GetAsync($"/api/boards/{boardId}/files/{new string('f', 129)}");

        await BoardApiTests.AssertValidationErrorAsync(tooLong, "fileId");
    }

    [Fact]
    public async Task FileAndBoardSizeLimitsAreEnforcedAsync()
    {
        using var limitedFactory = factory.WithWebHostBuilder(builder => builder
            .UseSetting("Files:MaxFileBytes", "10")
            .UseSetting("Files:MaxBoardFileBytes", "15"));

        var limitedClient = limitedFactory.CreateClient();

        var boardId = await CreateBoardAsync(limitedClient);

        var files = $"/api/boards/{boardId}/files";

        var tooLarge = await limitedClient.PutAsync($"{files}/big", BoardApiTests.PngContent(new byte[11]));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);

        var first = await limitedClient.PutAsync($"{files}/f1", BoardApiTests.PngContent(new byte[10]));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var overBoard = await limitedClient.PutAsync($"{files}/f2", BoardApiTests.PngContent(new byte[6]));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, overBoard.StatusCode);

        var fits = await limitedClient.PutAsync($"{files}/f3", BoardApiTests.PngContent(new byte[5]));

        Assert.Equal(HttpStatusCode.Created, fits.StatusCode);

        // a known file is accepted even when the board is full
        var again = await limitedClient.PutAsync($"{files}/f1", BoardApiTests.PngContent(new byte[10]));

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    private static async Task<Guid> CreateBoardAsync(HttpClient httpClient)
    {
        var response = await httpClient.PostAsJsonAsync("/api/boards", new { name = "Files" });

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();

        return created.GetProperty("id").GetGuid();
    }
}
