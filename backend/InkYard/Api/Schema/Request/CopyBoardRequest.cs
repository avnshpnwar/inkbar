namespace InkYard.Api.Schema.Request;

public class CopyBoardRequest
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("isSearchable")]
    public bool IsSearchable { get; set; } = true;
}
