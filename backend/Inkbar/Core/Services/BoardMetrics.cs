namespace Inkbar.Core.Services;

// the Inkbar meter (docs/architecture.md 13), read with dotnet-counters
public sealed class BoardMetrics : IDisposable
{
    public const string METER_NAME = "Inkbar";

    public const string ELEMENTS = "elements";

    public const string PRESENCE = "presence";

    public const string SAVED = "saved";

    public const string BOARD_FULL = "board_full";

    public const string SERVER_BUSY = "server_busy";

    private readonly Meter meter;

    private readonly Counter<long> framesSent;

    private readonly Histogram<double> tickDuration;

    private readonly Histogram<double> saveDuration;

    private readonly Counter<long> failedSaves;

    private readonly Counter<long> refusedJoins;

    public BoardMetrics(IMeterFactory meterFactory, BoardRegistry boardRegistry)
    {
        meter = meterFactory.Create(METER_NAME);

        meter.CreateObservableGauge(
            "inkbar.boards",
            () => boardRegistry.GetSessions().Count,
            "{board}",
            "Boards in memory");

        meter.CreateObservableGauge(
            "inkbar.members",
            () => boardRegistry.GetSessions().Sum(s => s.MemberCount),
            "{member}",
            "People connected to a board");

        meter.CreateObservableGauge(
            "inkbar.boards.memory",
            boardRegistry.GetResidentBytes,
            "By",
            "Memory used by the boards in memory, as counted for Residency:MaxResidentBytes");

        framesSent = meter.CreateCounter<long>("inkbar.frames.sent", "{frame}", "Frames sent to boards, by kind");

        tickDuration = meter.CreateHistogram<double>("inkbar.tick.duration", "ms", "Time one server tick takes");

        saveDuration = meter.CreateHistogram<double>("inkbar.save.duration", "ms", "Time one board's save takes");

        failedSaves = meter.CreateCounter<long>(
            "inkbar.save.failures",
            "{save}",
            "Saves that failed and wait for a retry");

        refusedJoins = meter.CreateCounter<long>("inkbar.joins.refused", "{join}", "Joins refused, by reason");
    }

    public void Dispose() => meter.Dispose();

    public void RecordFrame(string kind) => framesSent.Add(1, KeyValuePair.Create<string, object?>("kind", kind));

    public void RecordTick(string kind, TimeSpan duration)
    {
        tickDuration.Record(duration.TotalMilliseconds, KeyValuePair.Create<string, object?>("kind", kind));
    }

    public void RecordSave(TimeSpan duration) => saveDuration.Record(duration.TotalMilliseconds);

    public void RecordFailedSave() => failedSaves.Add(1);

    public void RecordRefusedJoin(string reason)
    {
        refusedJoins.Add(1, KeyValuePair.Create<string, object?>("reason", reason));
    }
}
