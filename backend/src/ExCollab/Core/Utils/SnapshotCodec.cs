namespace ExCollab.Core.Utils;

// a snapshot is the gzip of a JSON array that holds each element's exact bytes
public static class SnapshotCodec
{
    // an element may use the reader's default depth of 64 by itself
    private const int MAX_DEPTH = 128;

    public static byte[] Encode(IReadOnlyList<ElementEntry> elements)
    {
        using MemoryStream buffer = new();

        using (GZipStream gzip = new(buffer, CompressionLevel.Optimal))
        {
            gzip.Write("["u8);

            for (var i = 0; i < elements.Count; i++)
            {
                if (i > 0)
                {
                    gzip.Write(","u8);
                }

                gzip.Write(elements[i].Data);
            }

            gzip.Write("]"u8);
        }

        return buffer.ToArray();
    }

    public static IReadOnlyList<ElementEntry> Decode(byte[] data)
    {
        using MemoryStream buffer = new();

        using (GZipStream gzip = new(new MemoryStream(data), CompressionMode.Decompress))
        {
            gzip.CopyTo(buffer);
        }

        var json = buffer.ToArray();

        Utf8JsonReader reader = new(json, new JsonReaderOptions { MaxDepth = MAX_DEPTH });

        reader.Read();

        List<ElementEntry> elements = [];

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            var start = (int)reader.TokenStartIndex;

            reader.Skip();

            elements.Add(ReadElement(json[start..(int)reader.BytesConsumed]));
        }

        return elements;
    }

    // the element was within the size limit when it was saved
    private static ElementEntry ReadElement(byte[] data) => ElementReader.Read(data, int.MaxValue) switch
    {
        ElementEntry entry => entry,
        ElementRejected rejected => throw new InvalidDataException(
            $"The snapshot holds an invalid element: {rejected.Reason}.")
    };
}
