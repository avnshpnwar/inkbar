namespace ExCollab.Api.Schema.Response;

public class MemberResponse
{
    [JsonPropertyName("userId")]
    public required string UserId { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    internal static MemberResponse FromMember(BoardMember member) => new()
    {
        UserId = member.UserId,
        Name = member.Name
    };
}

public class MemberLeftResponse
{
    [JsonPropertyName("userId")]
    public required string UserId { get; init; }
}
