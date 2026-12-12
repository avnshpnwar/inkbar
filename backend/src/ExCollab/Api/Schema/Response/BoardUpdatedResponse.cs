namespace ExCollab.Api.Schema.Response;

public class BoardUpdatedResponse
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("isSearchable")]
    public required bool IsSearchable { get; init; }
}
