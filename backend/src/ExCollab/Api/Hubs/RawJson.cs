namespace ExCollab.Api.Hubs;

// a JSON value the backend passes on without changing a byte: an element, or a
// presence or viewport payload
[JsonConverter(typeof(RawJsonConverter))]
public readonly record struct RawJson(byte[] Data);

public sealed class RawJsonConverter : JsonConverter<RawJson>
{
    public override RawJson Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);

        return new RawJson(JsonMarshal.GetRawUtf8Value(document.RootElement).ToArray());
    }

    public override void Write(
        Utf8JsonWriter writer,
        RawJson value,
        JsonSerializerOptions options)
    {
        // parsed when it arrived, so no second parse here
        writer.WriteRawValue(value.Data, skipInputValidation: true);
    }
}
