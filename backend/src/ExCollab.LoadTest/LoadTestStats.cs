namespace ExCollab.LoadTest;

public sealed class LoadTestStats
{
    private long recordFrom = long.MaxValue;

    private long connected;

    private long frames;

    private long bytes;

    private long sends;

    private long disconnects;

    private long missedFrames;

    private long serverErrors;

    private string? firstFailure;

    // from sending an edit to another person receiving it, server tick included
    public LatencyHistogram EditLatency { get; } = new();

    // from connecting to having the whole drawing
    public LatencyHistogram JoinLatency { get; } = new();

    public long Connected => Interlocked.Read(ref connected);

    public long Frames => Interlocked.Read(ref frames);

    public long Bytes => Interlocked.Read(ref bytes);

    public long Sends => Interlocked.Read(ref sends);

    public long Disconnects => Interlocked.Read(ref disconnects);

    public long MissedFrames => Interlocked.Read(ref missedFrames);

    public long ServerErrors => Interlocked.Read(ref serverErrors);

    public string? FirstFailure => Volatile.Read(ref firstFailure);

    private bool IsRecording => Stopwatch.GetTimestamp() >= Interlocked.Read(ref recordFrom);

    public void StartRecording() => Interlocked.Exchange(ref recordFrom, Stopwatch.GetTimestamp());

    public void AddConnected(int change) => Interlocked.Add(ref connected, change);

    public void AddFrame(int size)
    {
        if (!IsRecording)
            return;

        Interlocked.Increment(ref frames);

        Interlocked.Add(ref bytes, size);
    }

    public void AddSend()
    {
        if (IsRecording)
        {
            Interlocked.Increment(ref sends);
        }
    }

    public void AddEdit(long sentAt)
    {
        if (sentAt >= Interlocked.Read(ref recordFrom))
        {
            EditLatency.Record(Stopwatch.GetElapsedTime(sentAt));
        }
    }

    // failures count from the first second, also while people are joining
    public void AddDisconnect(Exception exception)
    {
        Interlocked.Increment(ref disconnects);

        SetFirstFailure($"{exception.GetType().Name}: {exception.Message}");
    }

    public void AddMissedFrames(long count) => Interlocked.Add(ref missedFrames, count);

    public void AddServerError(string message)
    {
        Interlocked.Increment(ref serverErrors);

        SetFirstFailure(message);
    }

    private void SetFirstFailure(string failure) => Interlocked.CompareExchange(ref firstFailure, failure, null);
}
