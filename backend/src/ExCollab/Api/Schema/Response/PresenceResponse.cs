namespace ExCollab.Api.Schema.Response;

public class PresenceResponse
{
    [JsonPropertyName("users")]
    public required List<UserPayloadResponse> Users { get; init; }

    internal static PresenceResponse FromUsers(IReadOnlyList<MemberPayload> users) => new()
    {
        Users = [.. users.Select(UserPayloadResponse.FromMemberPayload)]
    };
}

// also the payload of Viewport and Summoned
public class UserPayloadResponse
{
    [JsonPropertyName("userId")]
    public required string UserId { get; init; }

    [JsonPropertyName("payload")]
    public required RawJson Payload { get; init; }

    internal static UserPayloadResponse FromMemberPayload(MemberPayload memberPayload) => new()
    {
        UserId = memberPayload.UserId,
        Payload = new RawJson(memberPayload.Payload)
    };
}
