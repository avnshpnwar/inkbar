namespace ExCollab.Middlewares;

// refuses a hub connection without a known board before it is opened, so the
// client gets a plain 400 or 404
public class BoardConnectionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, BoardService boardService)
    {
        var boardId = GetBoardId(context.Request);

        await boardService.EnsureBoardExistsAsync(boardId, context.RequestAborted);

        await next(context);
    }

    public static Guid GetBoardId(HttpRequest request)
    {
        if (Guid.TryParse(request.Query["boardId"], out var boardId))
            return boardId;

        Dictionary<string, List<string>> errors = new() { ["boardId"] = ["boardId must be a UUID."] };

        throw new ProblemException(HttpStatusCode.BadRequest, "Validation failed", errors);
    }
}
