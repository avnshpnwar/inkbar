namespace ExCollab.Api.Schema.Response;

public class BoardSearchItemResponse
{
    [JsonPropertyName("id")]
    public required Guid Id { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("updatedAt")]
    public required DateTimeOffset UpdatedAt { get; init; }

    internal static BoardSearchItemResponse FromBoard(Board board) => new()
    {
        Id = board.Id,
        Name = board.Name,
        UpdatedAt = board.UpdatedAt.ToUniversalTime()
    };
}
