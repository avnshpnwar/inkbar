namespace InkYard.Api.Schema.Request;

public class StopPresentingRequest
{
    // the presenter to stop, so a late request never ends the next presentation
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;
}
