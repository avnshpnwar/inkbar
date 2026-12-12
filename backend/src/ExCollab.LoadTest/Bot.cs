namespace ExCollab.LoadTest;

// one person on a board. An active one moves the cursor 20 times a second and
// drags a shape half of the time; the others watch, and leave and come back
public sealed class Bot(
    LoadTestOptions options,
    LoadTestStats stats,
    HttpClient httpClient,
    Guid boardId,
    string name,
    bool isActive)
{
    private const int SHAPES = 10;

    private const int TICKS_PER_DRAG = 100;

    private static readonly TimeSpan moveInterval = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan pingInterval = TimeSpan.FromSeconds(10);

    // about the size of a small Excalidraw shape
    private static readonly string padding = new('x', 450);

    // versions continue after a reconnect, as they do in Excalidraw
    private int version;

    private long ticks;

    public static string NewElement(string id, int version, long sentAt)
    {
        return $$"""{"id":"{{id}}","version":{{version}},"versionNonce":1,"t":{{sentAt}},"pad":"{{padding}}"}""";
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using var session = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            if (!isActive)
            {
                session.CancelAfter(TimeSpan.FromSeconds(Random.Shared.Next(120, 480)));
            }

            try
            {
                await RunSessionAsync(session);
            }
            catch (Exception) when (session.IsCancellationRequested)
            {
                // the person left, or the test is over
            }
            catch (Exception ex)
            {
                stats.AddDisconnect(ex);

                // the reconnect rule of docs/architecture.md 7.6
                await Task
                    .Delay(Random.Shared.Next(5000), cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private async Task RunSessionAsync(CancellationTokenSource session)
    {
        using HubSocket hubSocket = new();

        var startedAt = Stopwatch.GetTimestamp();

        await hubSocket.ConnectAsync(options.Url, boardId, session.Token);

        await hubSocket.InvokeAsync("Join", $$"""{"name":"{{name}}"}""", session.Token);

        stats.AddConnected(1);

        try
        {
            await httpClient.GetByteArrayAsync($"/api/boards/{boardId}/scene", session.Token);

            stats.JoinLatency.Record(Stopwatch.GetElapsedTime(startedAt));

            var receiving = ReceiveAsync(hubSocket, session.Token);

            var sending = isActive ? DrawAsync(hubSocket, session.Token) : WatchAsync(hubSocket, session.Token);

            var finished = await Task.WhenAny(receiving, sending);

            // the failure that ended the session, not the cancellation it causes
            var exception = finished.Exception?.InnerException;

            if (exception != null && !session.IsCancellationRequested)
            {
                stats.AddDisconnect(exception);
            }

            await session.CancelAsync();

            await Task.WhenAll(receiving, sending);
        }
        finally
        {
            stats.AddConnected(-1);
        }
    }

    private async Task DrawAsync(HubSocket hubSocket, CancellationToken cancellationToken)
    {
        // people do not move in step
        await Task.Delay(Random.Shared.Next(50), cancellationToken);

        using PeriodicTimer timer = new(moveInterval);

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            ticks++;

            await hubSocket.SendAsync(
                "UpdatePresence",
                $$"""{"pointer":{"x":{{ticks % 1000}},"y":{{ticks % 700}},"tool":"pointer"},"button":"up"}""",
                cancellationToken);

            stats.AddSend();

            // 5 s dragging a shape at 10 pushes a second, then 5 s only moving
            if (ticks / TICKS_PER_DRAG % 2 == 0 && ticks % 2 == 0)
            {
                var shape = ticks / (TICKS_PER_DRAG * 2) % SHAPES;

                var element = NewElement($"{name}-{shape}", ++version, Stopwatch.GetTimestamp());

                await hubSocket.SendAsync("PushElements", $"[{element}]", cancellationToken);
            }

            if (ticks % (pingInterval / moveInterval) == 0)
            {
                await hubSocket.PingAsync(cancellationToken);
            }
        }
    }

    private static async Task WatchAsync(HubSocket hubSocket, CancellationToken cancellationToken)
    {
        while (true)
        {
            await Task.Delay(pingInterval, cancellationToken);

            await hubSocket.PingAsync(cancellationToken);
        }
    }

    private async Task ReceiveAsync(HubSocket hubSocket, CancellationToken cancellationToken)
    {
        var lastSeq = 0L;

        while (true)
        {
            var message = await hubSocket.ReadMessageAsync(cancellationToken);

            stats.AddFrame(message.Length);

            // the event name is near the start; elements never get scanned for it
            var head = message.Span[..Math.Min(message.Length, 64)];

            if (head.IndexOf("\"target\":\"Elements\""u8) >= 0)
            {
                lastSeq = ReadElements(message.Span, lastSeq);
            }
            else if (head.IndexOf("\"target\":\"Error\""u8) >= 0)
            {
                stats.AddServerError(Encoding.UTF8.GetString(message.Span));
            }
            else if (head.StartsWith("{\"type\":7"u8))
            {
                throw new WebSocketException($"The server closed: {Encoding.UTF8.GetString(message.Span)}");
            }
        }
    }

    private long ReadElements(ReadOnlySpan<byte> message, long lastSeq)
    {
        var seq = ReadNumber(message, "\"seq\":"u8, out _);

        if (lastSeq > 0 && seq != lastSeq + 1)
        {
            stats.AddMissedFrames(Math.Max(1, seq - lastSeq - 1));
        }

        while (true)
        {
            var sentAt = ReadNumber(message, "\"t\":"u8, out var position);

            if (position < 0)
                return seq;

            stats.AddEdit(sentAt);

            message = message[position..];
        }
    }

    // position is behind the number, or -1 when the property is missing
    private static long ReadNumber(
        ReadOnlySpan<byte> message,
        ReadOnlySpan<byte> property,
        out int position)
    {
        var index = message.IndexOf(property);

        if (index < 0)
        {
            position = -1;

            return 0;
        }

        position = index + property.Length;

        var number = 0L;

        while (position < message.Length && message[position] is >= (byte)'0' and <= (byte)'9')
        {
            number = number * 10 + message[position] - '0';

            position++;
        }

        return number;
    }
}
