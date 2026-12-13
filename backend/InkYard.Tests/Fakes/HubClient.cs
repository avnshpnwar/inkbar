namespace InkYard.Tests.Fakes;

// a real SignalR client over the in-memory server's WebSockets
public sealed class HubClient : IAsyncDisposable
{
    private static readonly TimeSpan timeout = TimeSpan.FromSeconds(10);

    private static readonly string[] eventNames =
    [
        "Elements",
        "Saved",
        "Presence",
        "MemberJoined",
        "MemberLeft",
        "Followers",
        "Viewport",
        "Summoned",
        "Presenting",
        "BoardUpdated",
        "BoardDeleted",
        "Error"
    ];

    private readonly Dictionary<string, Channel<JsonElement>> events = eventNames.ToDictionary(
        name => name,
        _ => Channel.CreateUnbounded<JsonElement>());

    private readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private HubClient(WebApplicationFactory<Program> factory, string query)
    {
        Connection = new HubConnectionBuilder()
            .WithUrl($"http://localhost/hubs/board{query}", HttpTransportType.WebSockets, options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();

                options.WebSocketFactory = async (context, cancellationToken) =>
                    await factory.Server.CreateWebSocketClient().ConnectAsync(context.Uri, cancellationToken);
            })
            .Build();

        foreach (var (name, channel) in events.Where(e => e.Key != "BoardDeleted"))
        {
            Connection.On<JsonElement>(name, payload => channel.Writer.TryWrite(payload));
        }

        // the only event without a payload
        Connection.On("BoardDeleted", () => events["BoardDeleted"].Writer.TryWrite(default));

        Connection.Closed += _ =>
        {
            closed.TrySetResult();

            return Task.CompletedTask;
        };
    }

    public HubConnection Connection { get; }

    public string UserId { get; private set; } = "";

    public static async Task<HubClient> ConnectAsync(WebApplicationFactory<Program> factory, string query)
    {
        HubClient client = new(factory, query);

        try
        {
            await client.Connection.StartAsync();
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }

        return client;
    }

    public static async Task<HubClient> JoinAsync(
        WebApplicationFactory<Program> factory,
        Guid boardId,
        string name)
    {
        var client = await ConnectAsync(factory, $"?boardId={boardId}");

        await client.JoinAsync(new { name });

        return client;
    }

    public async Task<JsonElement> JoinAsync(object joinRequest)
    {
        var joined = await Connection.InvokeAsync<JsonElement>("Join", joinRequest);

        UserId = joined.GetProperty("userId").GetString()!;

        return joined;
    }

    public Task<JsonElement> PushAsync(params string[] elements)
    {
        JsonElement[] parsed = [.. elements.Select(e => JsonSerializer.Deserialize<JsonElement>(e))];

        return Connection.InvokeAsync<JsonElement>("PushElements", parsed);
    }

    public async Task<JsonElement> NextAsync(string eventName)
    {
        return await events[eventName].Reader
            .ReadAsync()
            .AsTask()
            .WaitAsync(timeout);
    }

    public bool HasReceived(string eventName) => events[eventName].Reader.TryPeek(out _);

    public Task WaitUntilClosedAsync() => closed.Task.WaitAsync(timeout);

    public ValueTask DisposeAsync() => Connection.DisposeAsync();
}
