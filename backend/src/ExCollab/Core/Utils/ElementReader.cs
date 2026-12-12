namespace ExCollab.Core.Utils;

// reads the five fields the backend needs from one raw Excalidraw element and
// skips everything else; the element's bytes are kept as they arrived
public static class ElementReader
{
    // column widths in 001_Init.sql
    private const int MAX_ID_LENGTH = 64;
    public const int MAX_FILE_ID_LENGTH = 128;

    public static ElementReadResult Read(byte[] data, int maxElementBytes)
    {
        if (data.Length > maxElementBytes)
            return new ElementRejected(ElementRejection.TooLarge);

        try
        {
            return ReadObject(data);
        }
        catch (JsonException)
        {
            return new ElementRejected(ElementRejection.NotAnObject);
        }
    }

    private static ElementReadResult ReadObject(byte[] data)
    {
        var reader = new Utf8JsonReader(data);

        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            return new ElementRejected(ElementRejection.NotAnObject);

        string? id = null;
        int? version = null;
        long? versionNonce = null;
        var isDeleted = false;
        string? fileId = null;

        // only top-level properties: Skip() steps over nested values whole, so a
        // nested "id" or "version" (customData, for example) is never read
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("id"u8))
            {
                reader.Read();

                id = ReadAsciiString(ref reader, MAX_ID_LENGTH);

                if (id == null)
                    return new ElementRejected(ElementRejection.InvalidId);
            }
            else if (reader.ValueTextEquals("version"u8))
            {
                reader.Read();

                if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var value) || value < 1)
                    return new ElementRejected(ElementRejection.InvalidVersion);

                version = value;
            }
            else if (reader.ValueTextEquals("versionNonce"u8))
            {
                reader.Read();

                if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out var value))
                    return new ElementRejected(ElementRejection.InvalidVersionNonce);

                versionNonce = value;
            }
            else if (reader.ValueTextEquals("isDeleted"u8))
            {
                reader.Read();

                if (reader.TokenType is not (JsonTokenType.True or JsonTokenType.False))
                    return new ElementRejected(ElementRejection.InvalidIsDeleted);

                isDeleted = reader.GetBoolean();
            }
            else if (reader.ValueTextEquals("fileId"u8))
            {
                reader.Read();

                fileId = null;

                if (reader.TokenType != JsonTokenType.Null)
                {
                    fileId = ReadAsciiString(ref reader, MAX_FILE_ID_LENGTH);

                    if (fileId == null)
                        return new ElementRejected(ElementRejection.InvalidFileId);
                }
            }
            else
            {
                reader.Skip();
            }
        }

        // throws on anything after the object, so "{...} x" is not an object
        if (reader.TokenType != JsonTokenType.EndObject || reader.Read())
            return new ElementRejected(ElementRejection.NotAnObject);

        if (id == null)
            return new ElementRejected(ElementRejection.InvalidId);

        if (version == null)
            return new ElementRejected(ElementRejection.InvalidVersion);

        if (versionNonce == null)
            return new ElementRejected(ElementRejection.InvalidVersionNonce);

        return new ElementEntry(id, version.Value, versionNonce.Value, isDeleted, fileId, data);
    }

    // ids are stored in ASCII columns: printable ASCII only, no spaces
    public static bool IsAsciiId([NotNullWhen(true)] string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length > maxLength)
            return false;

        foreach (var character in value)
        {
            if (character is < '!' or > '~')
                return false;
        }

        return true;
    }

    private static string? ReadAsciiString(ref Utf8JsonReader reader, int maxLength)
    {
        if (reader.TokenType != JsonTokenType.String)
            return null;

        var value = reader.GetString();

        return IsAsciiId(value, maxLength) ? value : null;
    }
}
