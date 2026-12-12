namespace ExCollab.Api.Schema.Response;

public class SnapshotResponse
{
    [JsonPropertyName("id")]
    public required Guid Id { get; init; }

    [JsonPropertyName("takenAt")]
    public required DateTimeOffset TakenAt { get; init; }

    [JsonPropertyName("elementCount")]
    public required int ElementCount { get; init; }

    internal static SnapshotResponse FromSummary(SnapshotSummary snapshotSummary) => new()
    {
        Id = snapshotSummary.Id,
        TakenAt = snapshotSummary.TakenAt.ToUniversalTime(),
        ElementCount = snapshotSummary.ElementCount
    };
}
