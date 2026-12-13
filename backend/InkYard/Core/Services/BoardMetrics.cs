namespace InkYard.Core.Services;

// the InkYard meter (docs/architecture.md 13), read with dotnet-counters
public sealed class BoardMetrics : IDisposable
{
    public const string METER_NAME = "InkYard";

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
            "inkyard.boards",
            () => boardRegistry.GetSessions().Count,
            "{board}",
            "Boards in memory");

        meter.CreateObservableGauge(
            "inkyard.members",
            () => boardRegistry.GetSessions().Sum(s => s.MemberCount),
            "{member}",
            "People connected to a board");

        meter.CreateObservableGauge(
            "inkyard.boards.memory",
            boardRegistry.GetResidentBytes,
            "By",
            "Memory used by the boards in memory, as counted for Residency:MaxResidentBytes");

        framesSent = meter.CreateCounter<long>("inkyard.frames.sent", "{frame}", "Frames sent to boards, by kind");

        tickDuration = meter.CreateHistogram<double>("inkyard.tick.duration", "ms", "Time one server tick takes");

        saveDuration = meter.CreateHistogram<double>("inkyard.save.duration", "ms", "Time one board's save takes");

        failedSaves = meter.CreateCounter<long>(
            "inkyard.save.failures",
            "{save}",
            "Saves that failed and wait for a retry");

        refusedJoins = meter.CreateCounter<long>("inkyard.joins.refused", "{join}", "Joins refused, by reason");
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
