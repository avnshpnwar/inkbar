namespace ExCollab.Api.Schema.Request;

// epoch and lastSeq come from an earlier join and ask for the changes only
public class JoinRequest
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("epoch")]
    public Guid? Epoch { get; set; }

    [JsonPropertyName("lastSeq")]
    public long? LastSeq { get; set; }
}
