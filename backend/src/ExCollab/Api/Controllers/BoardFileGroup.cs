namespace ExCollab.Api.Controllers;

using static BoardFileApiHandler;

public static class BoardFileGroup
{
    extension(IEndpointRouteBuilder app)
    {
        public RouteGroupBuilder MapBoardFileApis()
        {
            var boardFileApi = app.MapGroup("/boards/{boardId:guid}/files").WithTags("Board file");

            boardFileApi
                .MapPut("/{fileId}", (
                    Guid boardId,
                    string fileId,
                    HttpRequest request,
                    BoardFileService boardFileService,
                    IOptions<FilesOptions> filesOptions,
                    CancellationToken cancellationToken) =>
                    UploadFileAsync(
                        boardId,
                        fileId,
                        request,
                        boardFileService,
                        filesOptions,
                        cancellationToken))
                .Produces(StatusCodes.Status201Created)
                .Produces(StatusCodes.Status200OK)
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .Produces<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)
                .Produces<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)
                .WithName("UploadFile")
                .WithSummary("Upload file")
                .WithDescription("Store the raw request body as a file of the board, with Content-Type " +
                    "as its mime type. 201 when stored, 200 when the board already has this fileId.");

            boardFileApi
                .MapGet("/{fileId}", (
                    Guid boardId,
                    string fileId,
                    HttpResponse response,
                    BoardFileService boardFileService,
                    CancellationToken cancellationToken) =>
                    GetFileAsync(boardId, fileId, response, boardFileService, cancellationToken))
                .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .WithName("GetFile")
                .WithSummary("Get file")
                .WithDescription("Return the file's bytes. A file never changes, so it may be cached " +
                    "forever.");

            return boardFileApi;
        }
    }
}

internal static class BoardFileApiHandler
{
    private const string FILE_CACHE_CONTROL = "public, max-age=31536000, immutable";

    // an uploaded SVG must not run script on the API origin
    private const string FILE_CONTENT_SECURITY_POLICY = "default-src 'none'; style-src 'unsafe-inline'; sandbox";

    private const int READ_CHUNK_BYTES = 64 * 1024;

    internal static async Task<IResult> UploadFileAsync(
        Guid boardId,
        string fileId,
        HttpRequest request,
        BoardFileService boardFileService,
        IOptions<FilesOptions> filesOptions,
        CancellationToken cancellationToken)
    {
        var data = await ReadBodyAsync(request.Body, filesOptions.Value.MaxFileBytes, cancellationToken);

        var created = await boardFileService.UploadFileAsync(
            boardId,
            fileId,
            request.ContentType,
            data,
            cancellationToken);

        if (!created)
            return TypedResults.Ok();

        return TypedResults.Created($"/api/boards/{boardId}/files/{Uri.EscapeDataString(fileId)}");
    }

    internal static async Task<IResult> GetFileAsync(
        Guid boardId,
        string fileId,
        HttpResponse response,
        BoardFileService boardFileService,
        CancellationToken cancellationToken)
    {
        var boardFile = await boardFileService.GetFileAsync(boardId, fileId, cancellationToken);

        response.Headers.CacheControl = FILE_CACHE_CONTROL;

        response.Headers.XContentTypeOptions = "nosniff";

        response.Headers.ContentSecurityPolicy = FILE_CONTENT_SECURITY_POLICY;

        // a file never changes, so its size and creation time identify it
        EntityTagHeaderValue entityTag = new($"\"{boardFile.Data.Length:x}-{boardFile.CreatedAt.UtcTicks:x}\"");

        return TypedResults.Bytes(boardFile.Data, boardFile.MimeType, entityTag: entityTag);
    }

    // reads at most maxBytes + 1 bytes: enough for Core to reject an oversized
    // file without this buffering all of it
    private static async Task<byte[]> ReadBodyAsync(
        Stream body,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        using MemoryStream buffer = new();

        var chunk = new byte[READ_CHUNK_BYTES];

        while (buffer.Length <= maxBytes)
        {
            var toRead = (int)Math.Min(chunk.Length, maxBytes + 1 - buffer.Length);

            var read = await body.ReadAsync(chunk.AsMemory(0, toRead), cancellationToken);

            if (read == 0)
                break;

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
