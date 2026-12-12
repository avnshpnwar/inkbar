namespace ExCollab.Api.Schema.Response;

public class FollowersResponse
{
    [JsonPropertyName("userIds")]
    public required List<string> UserIds { get; init; }
}
