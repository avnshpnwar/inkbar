namespace ExCollab.Api.Schema.Request;

public class FollowRequest
{
    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;
}
