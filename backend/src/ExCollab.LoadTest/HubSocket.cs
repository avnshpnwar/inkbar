namespace ExCollab.LoadTest;

// SignalR's JSON protocol over a plain WebSocket. The real client parses every
// message, which would measure the test machine instead of the server
public sealed class HubSocket : IDisposable
{
    private const byte RECORD_SEPARATOR = 0x1e;

    private readonly ClientWebSocket socket = new();

    private byte[] buffer = new byte[4096];

    private int start;

    private int end;

    public async Task ConnectAsync(Uri url, Guid boardId, CancellationToken cancellationToken)
    {
        UriBuilder builder = new(url)
        {
            Scheme = url.Scheme == Uri.UriSchemeHttps ? Uri.UriSchemeWss : Uri.UriSchemeWs,
            Path = "/hubs/board",
            Query = $"boardId={boardId}"
        };

        await socket.ConnectAsync(builder.Uri, cancellationToken);

        await SendAsync("""{"protocol":"json","version":1}""", cancellationToken);

        await ReadMessageAsync(cancellationToken);
    }

    // one send at a time; arguments is the JSON inside the brackets
    public Task SendAsync(string target, string arguments, CancellationToken cancellationToken)
    {
        return SendAsync($$"""{"type":1,"target":"{{target}}","arguments":[{{arguments}}]}""", cancellationToken);
    }

    public Task PingAsync(CancellationToken cancellationToken) => SendAsync("""{"type":6}""", cancellationToken);

    // waits for the server's answer and skips events that arrive before it, so
    // it is only used before the receive loop starts
    public async Task InvokeAsync(string target, string arguments, CancellationToken cancellationToken)
    {
        await SendAsync(
            $$"""{"type":1,"invocationId":"1","target":"{{target}}","arguments":[{{arguments}}]}""",
            cancellationToken);

        while (true)
        {
            var message = await ReadMessageAsync(cancellationToken);

            if (message.Span.StartsWith("{\"type\":3"u8))
                return;

            if (message.Span.IndexOf("\"target\":\"Error\""u8) >= 0)
                throw new InvalidOperationException(Encoding.UTF8.GetString(message.Span));
        }
    }

    // the result is only valid until the next call
    public async ValueTask<ReadOnlyMemory<byte>> ReadMessageAsync(CancellationToken cancellationToken)
    {
        var searchFrom = start;

        while (true)
        {
            var length = buffer.AsSpan(searchFrom, end - searchFrom).IndexOf(RECORD_SEPARATOR);

            if (length >= 0)
            {
                var message = buffer.AsMemory(start, searchFrom + length - start);

                start = searchFrom + length + 1;

                return message;
            }

            MakeRoom();

            searchFrom = end;

            var received = await socket.ReceiveAsync(buffer.AsMemory(end), cancellationToken);

            if (received.MessageType == WebSocketMessageType.Close)
                throw new WebSocketException($"The server closed the connection: {socket.CloseStatusDescription}");

            end += received.Count;
        }
    }

    public void Dispose() => socket.Dispose();

    private async Task SendAsync(string message, CancellationToken cancellationToken)
    {
        var data = new byte[Encoding.UTF8.GetByteCount(message) + 1];

        Encoding.UTF8.GetBytes(message, data);

        data[^1] = RECORD_SEPARATOR;

        await socket.SendAsync(data, WebSocketMessageType.Text, true, cancellationToken);
    }

    private void MakeRoom()
    {
        if (start > 0)
        {
            buffer.AsSpan(start, end - start).CopyTo(buffer);

            end -= start;

            start = 0;
        }

        if (end == buffer.Length)
        {
            Array.Resize(ref buffer, buffer.Length * 2);
        }
    }
}
