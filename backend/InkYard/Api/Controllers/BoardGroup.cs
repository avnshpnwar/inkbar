namespace InkYard.Api.Controllers;

using static BoardApiHandler;

public static class BoardGroup
{
    extension(IEndpointRouteBuilder app)
    {
        public RouteGroupBuilder MapBoardApis()
        {
            var boardApi = app.MapGroup("/boards").WithTags("Board");

            boardApi
                .MapPost("", (
                    [FromBody] CreateBoardRequest createBoardRequest,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    CreateBoardAsync(createBoardRequest, boardService, cancellationToken))
                .Produces<CreateBoardResponse>(StatusCodes.Status201Created)
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
                .WithName("CreateBoard")
                .WithSummary("Create board")
                .WithDescription("Create a board with a name (1-100 characters) and a search flag " +
                    "(default true). Returns the new board id.");

            boardApi
                .MapGet("/search", (
                    [FromQuery(Name = "q")] string? query,
                    int? page,
                    int? pageSize,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    SearchBoardsAsync(query, page, pageSize, boardService, cancellationToken))
                .Produces<SearchBoardsResponse>(StatusCodes.Status200OK)
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
                .WithName("SearchBoards")
                .WithSummary("Search boards")
                .WithDescription("Find searchable boards whose name has a word starting with each word of q, best " +
                    "match first. page starts at 1; pageSize defaults to 20, at most 50.");

            boardApi
                .MapGet("/{boardId:guid}", (
                    Guid boardId,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    GetBoardAsync(boardId, boardService, cancellationToken))
                .Produces<BoardResponse>(StatusCodes.Status200OK)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .WithName("GetBoard")
                .WithSummary("Get board")
                .WithDescription("Return the board's name, search flag and timestamps.");

            boardApi
                .MapPatch("/{boardId:guid}", (
                    Guid boardId,
                    [FromBody] UpdateBoardRequest updateBoardRequest,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    UpdateBoardAsync(boardId, updateBoardRequest, boardService, cancellationToken))
                .Produces<BoardResponse>(StatusCodes.Status200OK)
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .WithName("UpdateBoard")
                .WithSummary("Rename board or change its search flag")
                .WithDescription("Change the name, the search flag or both. A missing property keeps " +
                    "its value.");

            boardApi
                .MapDelete("/{boardId:guid}", (
                    Guid boardId,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    DeleteBoardAsync(boardId, boardService, cancellationToken))
                .Produces(StatusCodes.Status204NoContent)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .WithName("DeleteBoard")
                .WithSummary("Delete board")
                .WithDescription("Nobody can open the board any more, and everyone on it is told. The server " +
                    "keeps its data for Maintenance:DeletedBoardRetentionDays.");

            boardApi
                .MapPost("/{boardId:guid}/copy", (
                    Guid boardId,
                    [FromBody] CopyBoardRequest copyBoardRequest,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    CopyBoardAsync(boardId, copyBoardRequest, boardService, cancellationToken))
                .Produces<CreateBoardResponse>(StatusCodes.Status201Created)
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .Produces<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)
                .WithName("CopyBoard")
                .WithSummary("Copy board")
                .WithDescription("Create a new board with the current drawing and its files, but without the " +
                    "snapshots. Returns the new board id; 503 when there is no room to load the board.");

            boardApi
                .MapGet("/{boardId:guid}/scene", (
                    Guid boardId,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    GetSceneAsync(boardId, boardService, cancellationToken))
                .Produces<SceneResponse>(StatusCodes.Status200OK)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .Produces<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)
                .WithName("GetScene")
                .WithSummary("Get board scene")
                .WithDescription("Return every element of the board, deleted ones included, with the " +
                    "epoch and seq to join with. Loads the board into memory; 503 when there is no room.");

            return boardApi;
        }
    }
}

internal static class BoardApiHandler
{
    internal static async Task<IResult> CreateBoardAsync(
        CreateBoardRequest createBoardRequest,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        var board = await boardService.CreateBoardAsync(
            createBoardRequest.Name,
            createBoardRequest.IsSearchable,
            cancellationToken);

        var result = await CreateBoardResponse.FromBoardAsync(board);

        return TypedResults.Created($"/api/boards/{board.Id}", result);
    }

    internal static async Task<IResult> SearchBoardsAsync(
        string? query,
        int? page,
        int? pageSize,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        var boardSearchResult = await boardService.SearchBoardsAsync(query, page, pageSize, cancellationToken);

        var result = await SearchBoardsResponse.FromSearchResultAsync(boardSearchResult);

        return TypedResults.Ok(result);
    }

    internal static async Task<IResult> GetBoardAsync(
        Guid boardId,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        var board = await boardService.GetBoardAsync(boardId, cancellationToken);

        var result = await BoardResponse.FromBoardAsync(board);

        return TypedResults.Ok(result);
    }

    internal static async Task<IResult> UpdateBoardAsync(
        Guid boardId,
        UpdateBoardRequest updateBoardRequest,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        var board = await boardService.UpdateBoardAsync(
            boardId,
            updateBoardRequest.Name,
            updateBoardRequest.IsSearchable,
            cancellationToken);

        var result = await BoardResponse.FromBoardAsync(board);

        return TypedResults.Ok(result);
    }

    internal static async Task<IResult> DeleteBoardAsync(
        Guid boardId,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        await boardService.DeleteBoardAsync(boardId, cancellationToken);

        return TypedResults.NoContent();
    }

    internal static async Task<IResult> CopyBoardAsync(
        Guid boardId,
        CopyBoardRequest copyBoardRequest,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        var newBoard = await boardService.CopyBoardAsync(
            boardId,
            copyBoardRequest.Name,
            copyBoardRequest.IsSearchable,
            cancellationToken);

        var result = await CreateBoardResponse.FromBoardAsync(newBoard);

        return TypedResults.Created($"/api/boards/{newBoard.Id}", result);
    }

    internal static async Task<IResult> GetSceneAsync(
        Guid boardId,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        // taken before the response starts, so 404 and 503 are still possible
        var boardScene = await boardService.GetSceneAsync(boardId, cancellationToken);

        return TypedResults.Stream(
            stream => SceneResponse.WriteAsync(stream, boardScene, cancellationToken),
            "application/json");
    }
}
