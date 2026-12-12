namespace ExCollab.Tests.Core.Utils;

public sealed class ElementReaderTests
{
    private const int MAX_ELEMENT_BYTES = 4096;

    [Fact]
    public void ReadsTheFiveFieldsAndKeepsTheExactBytes()
    {
        var data = Encoding.UTF8.GetBytes("""
            { "type": "image", "id": "img-1", "version": 7, "versionNonce": -42,
              "isDeleted": true, "fileId": "f0a1", "x": 1.50,
              "customData": { "id": "nested", "version": 99 }, "futureField": [1, {"a": null}] }
            """);

        var entry = ReadValid(data);

        Assert.Equal("img-1", entry.ElementId);

        Assert.Equal(7, entry.Version);

        Assert.Equal(-42, entry.VersionNonce);

        Assert.True(entry.IsDeleted);

        Assert.Equal("f0a1", entry.FileId);

        Assert.Same(data, entry.Data);
    }

    [Theory]
    [InlineData("""{"id":"a","version":1,"versionNonce":0}""")]
    [InlineData("""{"id":"a","version":1,"versionNonce":0,"fileId":null}""")]
    public void MissingOptionalFieldsUseDefaults(string json)
    {
        var entry = ReadValid(Encoding.UTF8.GetBytes(json));

        Assert.False(entry.IsDeleted);

        Assert.Null(entry.FileId);
    }

    [Fact]
    public void EscapedIdIsDecoded()
    {
        var entry = ReadValid(Encoding.UTF8.GetBytes("""{"id":"\u0061b","version":1,"versionNonce":1}"""));

        Assert.Equal("ab", entry.ElementId);
    }

    [Fact]
    public void LargestVersionAndNonceAreAccepted()
    {
        var json = """{"id":"a","version":2147483647,"versionNonce":9007199254740991}""";

        var entry = ReadValid(Encoding.UTF8.GetBytes(json));

        Assert.Equal(int.MaxValue, entry.Version);

        Assert.Equal(9007199254740991, entry.VersionNonce);
    }

    [Theory]
    [InlineData("[]", ElementRejection.NotAnObject)]
    [InlineData("3", ElementRejection.NotAnObject)]
    [InlineData("\"text\"", ElementRejection.NotAnObject)]
    [InlineData("""{"id":"a","version":1""", ElementRejection.NotAnObject)]
    [InlineData("""{"id":"a","version":1,"versionNonce":1} {}""", ElementRejection.NotAnObject)]
    [InlineData("not json", ElementRejection.NotAnObject)]
    [InlineData("""{"version":1,"versionNonce":1}""", ElementRejection.InvalidId)]
    [InlineData("""{"id":"","version":1,"versionNonce":1}""", ElementRejection.InvalidId)]
    [InlineData("""{"id":5,"version":1,"versionNonce":1}""", ElementRejection.InvalidId)]
    [InlineData("""{"id":"has space","version":1,"versionNonce":1}""", ElementRejection.InvalidId)]
    [InlineData("""{"id":"é","version":1,"versionNonce":1}""", ElementRejection.InvalidId)]
    [InlineData("""{"id":"a","versionNonce":1}""", ElementRejection.InvalidVersion)]
    [InlineData("""{"id":"a","version":0,"versionNonce":1}""", ElementRejection.InvalidVersion)]
    [InlineData("""{"id":"a","version":-1,"versionNonce":1}""", ElementRejection.InvalidVersion)]
    [InlineData("""{"id":"a","version":1.5,"versionNonce":1}""", ElementRejection.InvalidVersion)]
    [InlineData("""{"id":"a","version":2147483648,"versionNonce":1}""", ElementRejection.InvalidVersion)]
    [InlineData("""{"id":"a","version":"3","versionNonce":1}""", ElementRejection.InvalidVersion)]
    [InlineData("""{"id":"a","version":1}""", ElementRejection.InvalidVersionNonce)]
    [InlineData("""{"id":"a","version":1,"versionNonce":"1"}""", ElementRejection.InvalidVersionNonce)]
    [InlineData("""{"id":"a","version":1,"versionNonce":1,"isDeleted":"yes"}""", ElementRejection.InvalidIsDeleted)]
    [InlineData("""{"id":"a","version":1,"versionNonce":1,"fileId":5}""", ElementRejection.InvalidFileId)]
    [InlineData("""{"id":"a","version":1,"versionNonce":1,"fileId":""}""", ElementRejection.InvalidFileId)]
    public void InvalidElementsAreRejected(string json, ElementRejection expected)
    {
        Assert.Equal(expected, ReadRejection(Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public void IdLongerThanItsColumnIsRejected()
    {
        var json = $$"""{"id":"{{new string('a', 65)}}","version":1,"versionNonce":1}""";

        Assert.Equal(ElementRejection.InvalidId, ReadRejection(Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public void OversizedElementIsRejectedBeforeParsing()
    {
        var data = new byte[MAX_ELEMENT_BYTES + 1];

        Assert.Equal(ElementRejection.TooLarge, ReadRejection(data));
    }

    private static ElementEntry ReadValid(byte[] data)
    {
        return ElementReader.Read(data, MAX_ELEMENT_BYTES) switch
        {
            ElementEntry entry => entry,
            ElementRejected rejected => throw new InvalidOperationException($"Rejected: {rejected.Reason}")
        };
    }

    private static ElementRejection ReadRejection(byte[] data)
    {
        return ElementReader.Read(data, MAX_ELEMENT_BYTES) switch
        {
            ElementEntry entry => throw new InvalidOperationException($"Accepted: {entry.ElementId}"),
            ElementRejected rejected => rejected.Reason
        };
    }
}
