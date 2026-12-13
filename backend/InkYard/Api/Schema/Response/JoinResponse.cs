namespace InkYard.Api.Schema.Response;

public class JoinResponse
{
    private const string MODE_DELTA = "delta";

    private const string MODE_FULL = "full";

    [JsonPropertyName("userId")]
    public required string UserId { get; init; }

    [JsonPropertyName("mode")]
    public required string Mode { get; init; }

    [JsonPropertyName("epoch")]
    public required Guid Epoch { get; init; }

    [JsonPropertyName("seq")]
    public required long Seq { get; init; }

    // every change up to this seq is in the database
    [JsonPropertyName("savedSeq")]
    public required long SavedSeq { get; init; }

    // only in delta mode; in full mode the client loads the scene over HTTP
    [JsonPropertyName("elements")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RawJson>? Elements { get; init; }

    [JsonPropertyName("members")]
    public required List<MemberResponse> Members { get; init; }

    // null when nobody presents
    [JsonPropertyName("presenter")]
    public required UserPayloadResponse? Presenter { get; init; }

    internal static JoinResponse FromJoined(Joined joined)
    {
        var userId = joined.Connection.Member.UserId;

        List<MemberResponse> members = [.. joined.Members.Select(MemberResponse.FromMember)];

        var presenter = PresentingResponse.FromPresentation(joined.Presentation).Presenter;

        return joined.Changes switch
        {
            ElementDelta delta => new JoinResponse
            {
                UserId = userId,
                Mode = MODE_DELTA,
                Epoch = delta.Epoch,
                Seq = delta.Seq,
                SavedSeq = delta.SavedSeq,
                Elements = [.. delta.Elements.Select(e => new RawJson(e.Data))],
                Members = members,
                Presenter = presenter
            },
            FullLoadRequired full => new JoinResponse
            {
                UserId = userId,
                Mode = MODE_FULL,
                Epoch = full.Epoch,
                Seq = full.Seq,
                SavedSeq = full.SavedSeq,
                Members = members,
                Presenter = presenter
            }
        };
    }
}
