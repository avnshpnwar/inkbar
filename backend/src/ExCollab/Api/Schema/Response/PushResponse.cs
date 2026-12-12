namespace ExCollab.Api.Schema.Response;

public class PushResponse
{
    // the pushed elements are in the database once the saved seq reaches this
    [JsonPropertyName("seq")]
    public required long Seq { get; init; }
}
