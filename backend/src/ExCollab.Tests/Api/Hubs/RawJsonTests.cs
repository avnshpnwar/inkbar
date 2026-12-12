namespace ExCollab.Tests.Api.Hubs;

public sealed class RawJsonTests
{
    [Fact]
    public void ValuesKeepTheirExactBytes()
    {
        const string first = """{ "id" : "a",  "x": 1.50, "text":"\u0061 नमस्ते", "n":[1, {"b":null}] }""";

        const string second = """{"id":"b","big":12345678901234567890.10}""";

        var values = JsonSerializer.Deserialize<List<RawJson>>($"[ {first} ,{second}]")!;

        Assert.Equal([first, second], values.Select(v => Encoding.UTF8.GetString(v.Data)));

        Assert.Equal($"[{first},{second}]", JsonSerializer.Serialize(values));
    }
}
