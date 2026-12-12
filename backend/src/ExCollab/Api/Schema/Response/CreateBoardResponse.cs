namespace ExCollab.Api.Schema.Response;

public class CreateBoardResponse
{
    [JsonPropertyName("id")]
    public required Guid Id { get; init; }

    internal static Task<CreateBoardResponse> FromBoardAsync(Board board)
    {
        CreateBoardResponse createBoardResponse = new() { Id = board.Id };

        return Task.FromResult(createBoardResponse);
    }
}
