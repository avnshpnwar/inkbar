namespace ExCollab.LoadTest;

// one bucket per millisecond, so recording is cheap from any thread
public sealed class LatencyHistogram
{
    private const int MAX_MS = 30_000;

    private readonly long[] buckets = new long[MAX_MS + 1];

    public void Record(TimeSpan latency)
    {
        var bucket = (int)Math.Clamp(latency.TotalMilliseconds, 0, MAX_MS);

        Interlocked.Increment(ref buckets[bucket]);
    }

    public long Count => buckets.Sum();

    public int GetPercentile(double percentile)
    {
        var rank = (long)Math.Ceiling(Count * percentile / 100);

        var seen = 0L;

        for (var ms = 0; ms <= MAX_MS; ms++)
        {
            seen += buckets[ms];

            if (seen >= rank && seen > 0)
                return ms;
        }

        return 0;
    }

    public override string ToString() =>
        $"p50 {GetPercentile(50)} ms, p95 {GetPercentile(95)} ms, p99 {GetPercentile(99)} ms, " +
        $"max {GetPercentile(100)} ms";
}
