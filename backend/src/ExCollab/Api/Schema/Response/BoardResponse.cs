namespace ExCollab.Api.Schema.Response;

public class BoardResponse
{
    [JsonPropertyName("id")]
    public required Guid Id { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("isSearchable")]
    public required bool IsSearchable { get; init; }

    [JsonPropertyName("createdAt")]
    public required DateTimeOffset CreatedAt { get; init; }

    [JsonPropertyName("updatedAt")]
    public required DateTimeOffset UpdatedAt { get; init; }

    internal static Task<BoardResponse> FromBoardAsync(Board board)
    {
        BoardResponse boardResponse = new()
        {
            Id = board.Id,
            Name = board.Name,
            IsSearchable = board.IsSearchable,
            CreatedAt = board.CreatedAt.ToUniversalTime(),
            UpdatedAt = board.UpdatedAt.ToUniversalTime()
        };

        return Task.FromResult(boardResponse);
    }
}
