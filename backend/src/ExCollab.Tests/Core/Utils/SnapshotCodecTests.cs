namespace ExCollab.Tests.Core.Utils;

public sealed class SnapshotCodecTests
{
    [Fact]
    public void ElementsRoundTripByteForByte()
    {
        // an element may nest 64 levels, and the snapshot's array adds one more
        var nested = new string('[', 63) + new string(']', 63);

        string[] stored =
        [
            """{ "id":"a",  "version":2,"versionNonce":5, "custom":{"nested":[1, 2.50, "✓ ],["]} }""",
            """{"id":"img","version":3,"versionNonce":4294967295,"fileId":"f1","unknown":null}""",
            $$"""{"id":"deep","version":1,"versionNonce":1,"points":{{nested}}}"""
        ];

        List<ElementEntry> elements = [.. stored.Select(ReadElement)];

        var decoded = SnapshotCodec.Decode(SnapshotCodec.Encode(elements));

        Assert.Equal(stored, decoded.Select(e => Encoding.UTF8.GetString(e.Data)));

        Assert.Equal(
            elements.Select(e => (e.ElementId, e.Version, e.VersionNonce, e.FileId)),
            decoded.Select(e => (e.ElementId, e.Version, e.VersionNonce, e.FileId)));
    }

    [Fact]
    public void SnapshotMayBeEmpty()
    {
        Assert.Empty(SnapshotCodec.Decode(SnapshotCodec.Encode([])));
    }

    private static ElementEntry ReadElement(string json)
    {
        var outcome = ElementReader.Read(Encoding.UTF8.GetBytes(json), int.MaxValue);

        return Assert.IsType<ElementEntry>(outcome.Value);
    }
}
