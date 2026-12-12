namespace ExCollab.Api.Schema.Response;

public class SearchBoardsResponse
{
    [JsonPropertyName("items")]
    public required List<BoardSearchItemResponse> Items { get; init; }

    [JsonPropertyName("page")]
    public required int Page { get; init; }

    [JsonPropertyName("pageSize")]
    public required int PageSize { get; init; }

    internal static Task<SearchBoardsResponse> FromSearchResultAsync(BoardSearchResult boardSearchResult)
    {
        SearchBoardsResponse searchBoardsResponse = new()
        {
            Items = [.. boardSearchResult.Boards.Select(BoardSearchItemResponse.FromBoard)],
            Page = boardSearchResult.Page,
            PageSize = boardSearchResult.PageSize
        };

        return Task.FromResult(searchBoardsResponse);
    }
}
