namespace ExCollab.Api.Schema.Request;

public class CreateBoardRequest
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("isSearchable")]
    public bool IsSearchable { get; set; } = true;
}
