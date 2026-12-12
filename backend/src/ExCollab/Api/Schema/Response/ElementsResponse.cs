namespace ExCollab.Api.Schema.Response;

public class ElementsResponse
{
    [JsonPropertyName("epoch")]
    public required Guid Epoch { get; init; }

    [JsonPropertyName("seq")]
    public required long Seq { get; init; }

    [JsonPropertyName("elements")]
    public required List<RawJson> Elements { get; init; }

    internal static ElementsResponse FromFrame(ElementFrame elementFrame) => new()
    {
        Epoch = elementFrame.Epoch,
        Seq = elementFrame.Seq,
        Elements = [.. elementFrame.Elements.Select(e => new RawJson(e.Data))]
    };
}
