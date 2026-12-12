namespace ExCollab.Api.Schema.Request;

// a missing property keeps its current value
public class UpdateBoardRequest
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("isSearchable")]
    public bool? IsSearchable { get; set; }
}
