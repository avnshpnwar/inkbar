namespace InkYard.Tests.Api.Hubs;

public sealed class BoardHubTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("", HttpStatusCode.BadRequest)]
    [InlineData("?boardId=nope", HttpStatusCode.BadRequest)]
    [InlineData("?boardId=01890000-0000-7000-8000-000000000000", HttpStatusCode.NotFound)]
    public async Task ConnectionWithoutAKnownBoardIsRefusedAsync(string query, HttpStatusCode expected)
    {
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => HubClient.ConnectAsync(factory, query));

        Assert.Equal(expected, exception.StatusCode);
    }

    [Fact]
    public async Task PushReachesEveryMemberAndTheSenderUnchangedAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await using var bob = await HubClient.JoinAsync(factory, boardId, "Bob");

        const string element = """{"id":"a","version":1,"versionNonce":5,"x":1.50,"future":{"k":[1,null]}}""";

        await ann.PushAsync(element);

        foreach (var client in new[] { ann, bob })
        {
            var frame = await client.NextAsync("Elements");

            Assert.Equal(1, frame.GetProperty("seq").GetInt64());

            Assert.Equal(element, Assert.Single(frame.GetProperty("elements").EnumerateArray()).GetRawText());
        }
    }

    [Fact]
    public async Task MembersSeeEachOtherJoinAndLeaveAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        var bob = await HubClient.ConnectAsync(factory, $"?boardId={boardId}");

        var joined = await bob.JoinAsync(new { name = "Bob" });

        Assert.Equal("full", joined.GetProperty("mode").GetString());

        Assert.False(joined.TryGetProperty("elements", out _));

        var names = joined
            .GetProperty("members")
            .EnumerateArray()
            .Select(m => m.GetProperty("name").GetString())
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Ann", "Bob"], names);

        var announced = await ann.NextAsync("MemberJoined");

        Assert.Equal(bob.UserId, announced.GetProperty("userId").GetString());

        Assert.False(bob.HasReceived("MemberJoined"));

        await bob.DisposeAsync();

        Assert.Equal(bob.UserId, (await ann.NextAsync("MemberLeft")).GetProperty("userId").GetString());
    }

    [Fact]
    public async Task EveryoneIsToldThatTheBoardWasDeletedAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await using var bob = await HubClient.JoinAsync(factory, boardId, "Bob");

        await ann.PushAsync("""{"id":"last","version":1,"versionNonce":5}""");

        await factory.CreateClient().DeleteAsync($"/api/boards/{boardId}");

        await ann.NextAsync("BoardDeleted");

        await bob.NextAsync("BoardDeleted");

        // a client that stays cannot do anything
        await bob.Connection.SendAsync("SaveNow");

        Assert.Equal("NotFound", (await bob.NextAsync("Error")).GetProperty("code").GetString());

        await bob.WaitUntilClosedAsync();

        // what was drawn last is saved, for the case that the board is brought back
        await factory.Services
            .GetRequiredService<BoardPersistenceService>()
            .FlushAllAsync(CancellationToken.None);

        var repository = factory.Services.GetRequiredService<IBoardRepository>();

        Assert.Single(await repository.GetElementsAsync(boardId, CancellationToken.None));
    }

    [Fact]
    public async Task ReconnectGetsOnlyTheMissedChangesAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        var bob = await HubClient.JoinAsync(factory, boardId, "Bob");

        await ann.PushAsync("""{"id":"seen","version":1,"versionNonce":1}""");

        var epoch = (await bob.NextAsync("Elements")).GetProperty("epoch").GetGuid();

        await bob.DisposeAsync();

        await ann.NextAsync("MemberLeft");

        await ann.NextAsync("Elements");

        await ann.PushAsync("""{"id":"missed","version":1,"versionNonce":1,"isDeleted":true}""");

        await ann.NextAsync("Elements");

        await using var bobAgain = await HubClient.ConnectAsync(factory, $"?boardId={boardId}");

        var delta = await bobAgain.JoinAsync(new { name = "Bob", epoch, lastSeq = 1 });

        Assert.Equal("delta", delta.GetProperty("mode").GetString());

        Assert.Equal(2, delta.GetProperty("seq").GetInt64());

        var missed = Assert.Single(delta.GetProperty("elements").EnumerateArray());

        Assert.Equal("missed", missed.GetProperty("id").GetString());

        // joining again on the same connection keeps the user
        var userId = bobAgain.UserId;

        var full = await bobAgain.JoinAsync(new { name = "Bob", epoch = Guid.NewGuid(), lastSeq = 1 });

        Assert.Equal("full", full.GetProperty("mode").GetString());

        Assert.Equal(userId, bobAgain.UserId);

        Assert.Equal(2, full.GetProperty("members").GetArrayLength());
    }

    [Fact]
    public async Task EveryMemberLearnsWhenAChangeIsInTheDatabaseAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await using var bob = await HubClient.JoinAsync(factory, boardId, "Bob");

        var pushed = await ann.PushAsync("""{"id":"a","version":1,"versionNonce":1}""");

        await bob.Connection.InvokeAsync("SaveNow");

        var epoch = (await ann.NextAsync("Elements")).GetProperty("epoch").GetGuid();

        foreach (var client in new[] { ann, bob })
        {
            var saved = await client.NextAsync("Saved");

            Assert.Equal(epoch, saved.GetProperty("epoch").GetGuid());

            Assert.Equal(pushed.GetProperty("seq").GetInt64(), saved.GetProperty("seq").GetInt64());
        }

        await using var cid = await HubClient.ConnectAsync(factory, $"?boardId={boardId}");

        var joined = await cid.JoinAsync(new { name = "Cid" });

        Assert.Equal(1, joined.GetProperty("savedSeq").GetInt64());
    }

    [Fact]
    public async Task PresenceIsRelayedAndSentToNewcomersAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await ann.Connection.InvokeAsync("UpdatePresence", new { pointer = new { x = 1, y = 2 } });

        await ann.NextAsync("Presence");

        await using var bob = await HubClient.JoinAsync(factory, boardId, "Bob");

        var user = Assert.Single((await bob.NextAsync("Presence")).GetProperty("users").EnumerateArray());

        Assert.Equal(ann.UserId, user.GetProperty("userId").GetString());

        Assert.Equal("""{"pointer":{"x":1,"y":2}}""", user.GetProperty("payload").GetRawText());
    }

    [Fact]
    public async Task ViewportReachesOnlyFollowersAndSummonEveryoneElseAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await using var bob = await HubClient.JoinAsync(factory, boardId, "Bob");

        await using var cid = await HubClient.JoinAsync(factory, boardId, "Cid");

        await bob.Connection.InvokeAsync("Follow", new { userId = ann.UserId });

        var followers = await ann.NextAsync("Followers");

        Assert.Equal(bob.UserId, Assert.Single(followers.GetProperty("userIds").EnumerateArray()).GetString());

        await ann.Connection.InvokeAsync("UpdateViewport", new { zoom = 2 });

        var viewport = await bob.NextAsync("Viewport");

        Assert.Equal(ann.UserId, viewport.GetProperty("userId").GetString());

        Assert.Equal("""{"zoom":2}""", viewport.GetProperty("payload").GetRawText());

        await ann.Connection.InvokeAsync("Summon", new { zoom = 3 });

        await bob.NextAsync("Summoned");

        // events arrive in order, so a stray viewport would be here before this
        await cid.NextAsync("Summoned");

        Assert.False(cid.HasReceived("Viewport"));

        await bob.Connection.InvokeAsync("Unfollow");

        Assert.Equal(0, (await ann.NextAsync("Followers")).GetProperty("userIds").GetArrayLength());

        Assert.False(ann.HasReceived("Summoned"));
    }

    [Fact]
    public async Task PresentationReachesEveryoneAndAnyoneCanEndItAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await using var bob = await HubClient.JoinAsync(factory, boardId, "Bob");

        await ann.Connection.InvokeAsync("StartPresenting", new { zoom = 1 });

        foreach (var client in new[] { ann, bob })
        {
            var presenter = (await client.NextAsync("Presenting")).GetProperty("presenter");

            Assert.Equal(ann.UserId, presenter.GetProperty("userId").GetString());

            Assert.Equal("""{"zoom":1}""", presenter.GetProperty("payload").GetRawText());
        }

        await bob.Connection.InvokeAsync("StartPresenting", new { zoom = 9 });

        await AssertErrorAsync(bob, "AlreadyPresenting");

        await ann.Connection.InvokeAsync("UpdateViewport", new { zoom = 2 });

        Assert.Equal("""{"zoom":2}""", (await bob.NextAsync("Viewport")).GetProperty("payload").GetRawText());

        await using var cid = await HubClient.ConnectAsync(factory, $"?boardId={boardId}");

        var joined = await cid.JoinAsync(new { name = "Cid" });

        Assert.Equal("""{"zoom":2}""", joined.GetProperty("presenter").GetProperty("payload").GetRawText());

        await bob.Connection.InvokeAsync("StopPresenting", new { userId = ann.UserId });

        Assert.Equal(JsonValueKind.Null, (await ann.NextAsync("Presenting")).GetProperty("presenter").ValueKind);
    }

    [Fact]
    public async Task MembersAreToldAboutARenameAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await factory.CreateClient().PatchAsJsonAsync($"/api/boards/{boardId}", new { name = "Renamed" });

        var updated = await ann.NextAsync("BoardUpdated");

        Assert.Equal("Renamed", updated.GetProperty("name").GetString());

        Assert.True(updated.GetProperty("isSearchable").GetBoolean());
    }

    [Fact]
    public async Task RejectedInputIsReportedAndTheConnectionStaysOpenAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        await ann.PushAsync("""{"version":1}""", """{"id":"ok","version":1,"versionNonce":1}""");

        await AssertErrorAsync(ann, "ElementsRejected");

        Assert.Equal(1, (await ann.NextAsync("Elements")).GetProperty("elements").GetArrayLength());

        await ann.Connection.InvokeAsync("Follow", new { userId = ann.UserId });

        await AssertErrorAsync(ann, "InvalidFollow");

        await ann.Connection.InvokeAsync("UpdatePresence", new string('x', 3000));

        await AssertErrorAsync(ann, "PayloadTooLarge");

        Assert.Equal(HubConnectionState.Connected, ann.Connection.State);
    }

    [Theory]
    [InlineData("Unfollow", null, "NotJoined")]
    [InlineData("Join", " ", "InvalidName")]
    public async Task RefusedClientGetsTheErrorBeforeTheConnectionClosesAsync(
        string method,
        string? name,
        string expectedCode)
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.ConnectAsync(factory, $"?boardId={boardId}");

        object[] arguments = name == null ? [] : [new { name }];

        await ann.Connection.SendCoreAsync(method, arguments);

        await AssertErrorAsync(ann, expectedCode);

        await ann.WaitUntilClosedAsync();
    }

    [Fact]
    public async Task FullBoardIsRefusedAsync()
    {
        using var smallFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Collab:MaxMembersPerBoard", "1"));

        var boardId = await CreateBoardAsync(smallFactory);

        await using var ann = await HubClient.JoinAsync(smallFactory, boardId, "Ann");

        await using var bob = await HubClient.ConnectAsync(smallFactory, $"?boardId={boardId}");

        await bob.Connection.SendAsync("Join", new { name = "Bob" });

        await AssertErrorAsync(bob, "BoardFull");

        await bob.WaitUntilClosedAsync();
    }

    [Fact]
    public async Task PushIsAcceptedUpToTheMessageLimitAsync()
    {
        var boardId = await CreateBoardAsync(factory);

        await using var ann = await HubClient.JoinAsync(factory, boardId, "Ann");

        var text = new string('x', 400_000);

        await ann.PushAsync(
            $$"""{"id":"a","version":1,"versionNonce":1,"text":"{{text}}"}""",
            $$"""{"id":"b","version":1,"versionNonce":1,"text":"{{text}}"}""");

        Assert.Equal(2, (await ann.NextAsync("Elements")).GetProperty("elements").GetArrayLength());

        await ann.Connection.SendAsync("UpdatePresence", new string('x', 1_100_000));

        await ann.WaitUntilClosedAsync();
    }

    private static async Task AssertErrorAsync(HubClient client, string code)
    {
        Assert.Equal(code, (await client.NextAsync("Error")).GetProperty("code").GetString());
    }

    private static async Task<Guid> CreateBoardAsync(WebApplicationFactory<Program> host)
    {
        var response = await host.CreateClient().PostAsJsonAsync("/api/boards", new { name = "Realtime" });

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();

        return created.GetProperty("id").GetGuid();
    }
}
