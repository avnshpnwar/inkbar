namespace ExCollab.Api.Schema.Response;

// describes the scene for OpenAPI; the response itself is written by
// WriteAsync, which streams the stored element bytes unchanged
public class SceneResponse
{
    private const int FLUSH_THRESHOLD_BYTES = 64 * 1024;

    [JsonPropertyName("epoch")]
    public required Guid Epoch { get; init; }

    [JsonPropertyName("seq")]
    public required long Seq { get; init; }

    [JsonPropertyName("elements")]
    public required List<JsonElement> Elements { get; init; }

    internal static async Task WriteAsync(
        Stream stream,
        BoardScene boardScene,
        CancellationToken cancellationToken)
    {
        await using Utf8JsonWriter writer = new(stream);

        writer.WriteStartObject();

        writer.WriteString("epoch", boardScene.Epoch);

        writer.WriteNumber("seq", boardScene.Seq);

        writer.WriteStartArray("elements");

        foreach (var element in boardScene.Elements)
        {
            // checked by ElementReader when it arrived, so no second parse here
            writer.WriteRawValue(element.Data, skipInputValidation: true);

            if (writer.BytesPending > FLUSH_THRESHOLD_BYTES)
            {
                await writer.FlushAsync(cancellationToken);
            }
        }

        writer.WriteEndArray();

        writer.WriteEndObject();

        await writer.FlushAsync(cancellationToken);
    }
}
