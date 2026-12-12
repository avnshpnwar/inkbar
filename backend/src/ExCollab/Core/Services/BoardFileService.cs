namespace ExCollab.Core.Services;

public class BoardFileService(
    IBoardRepository boardRepository,
    IBoardFileRepository boardFileRepository,
    IOptions<FilesOptions> filesOptions,
    TimeProvider timeProvider)
{
    // true when the file was stored, false when the board already had it
    public async Task<bool> UploadFileAsync(
        Guid boardId,
        string fileId,
        string? contentType,
        byte[] data,
        CancellationToken cancellationToken)
    {
        EnsureFileId(fileId);

        var mimeType = EnsureMimeType(contentType, filesOptions.Value.AllowedMimeTypes);

        if (data.Length == 0)
            throw new ProblemException(HttpStatusCode.BadRequest, "The file is empty.");

        var maxFileBytes = filesOptions.Value.MaxFileBytes;

        if (data.Length > maxFileBytes)
        {
            throw new ProblemException(
                HttpStatusCode.RequestEntityTooLarge,
                $"A file may be at most {maxFileBytes} bytes.");
        }

        _ = await boardRepository.GetBoardAsync(boardId, cancellationToken)
            ?? throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the board.");

        var now = timeProvider.GetUtcNow();

        // an upload is idempotent: a known file is accepted even on a full board.
        // Renewing it keeps the nightly cleanup away until its element is saved
        if (await boardFileRepository.RenewFileAsync(boardId, fileId, now, cancellationToken))
            return false;

        var totalFileBytes = await boardFileRepository.GetTotalFileBytesAsync(boardId, cancellationToken);

        // uploads that run at the same moment may each pass this check, so a
        // board can pass the limit by a few files
        if (totalFileBytes + data.Length > filesOptions.Value.MaxBoardFileBytes)
        {
            throw new ProblemException(
                HttpStatusCode.RequestEntityTooLarge,
                "The board has reached its file storage limit.");
        }

        BoardFile boardFile = new()
        {
            BoardId = boardId,
            FileId = fileId,
            MimeType = mimeType,
            Data = data,
            CreatedAt = now
        };

        return await boardFileRepository.InsertFileAsync(boardFile, cancellationToken);
    }

    public async Task<BoardFile> GetFileAsync(
        Guid boardId,
        string fileId,
        CancellationToken cancellationToken)
    {
        EnsureFileId(fileId);

        return await boardFileRepository.GetFileAsync(boardId, fileId, cancellationToken)
            ?? throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the file.");
    }

    // the same rule as an element's fileId, so every referenced file can be stored
    public static void EnsureFileId(string fileId)
    {
        if (ElementReader.IsAsciiId(fileId, ElementReader.MAX_FILE_ID_LENGTH))
            return;

        Dictionary<string, List<string>> errors = new()
        {
            ["fileId"] = [$"fileId must be 1 to {ElementReader.MAX_FILE_ID_LENGTH} printable ASCII characters."]
        };

        throw new ProblemException(HttpStatusCode.BadRequest, "Validation failed", errors);
    }

    // returns the allowed type as configured, without parameters such as charset
    public static string EnsureMimeType(string? contentType, string allowedMimeTypes)
    {
        var mimeType = contentType?.Split(';')[0].Trim() ?? "";

        var allowed = allowedMimeTypes
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(m => m.Equals(mimeType, StringComparison.OrdinalIgnoreCase));

        return allowed ?? throw new ProblemException(
            HttpStatusCode.UnsupportedMediaType,
            $"Files of type '{mimeType}' are not allowed. Allowed types: {allowedMimeTypes}.");
    }
}
