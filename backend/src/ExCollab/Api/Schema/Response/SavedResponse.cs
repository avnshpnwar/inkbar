namespace ExCollab.Api.Schema.Response;

public class SavedResponse
{
    [JsonPropertyName("epoch")]
    public required Guid Epoch { get; init; }

    [JsonPropertyName("seq")]
    public required long Seq { get; init; }
}
