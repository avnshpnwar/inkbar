namespace InkYard.Core.Services;

public class BoardService(
    IBoardRepository repository,
    BoardRegistry boardRegistry,
    IBoardBroadcaster boardBroadcaster,
    TimeProvider timeProvider)
{
    public const int MAX_NAME_LENGTH = 100;

    public const int MAX_QUERY_LENGTH = 200;

    public const int DEFAULT_PAGE_SIZE = 20;

    public const int MAX_PAGE_SIZE = 50;

    // deeper pages of a name search are of no use, and the limit keeps the
    // offset far from int overflow
    public const int MAX_PAGE = 1000;

    // full-text operators of MySQL boolean mode; FTS5 quotes each word, so
    // removing these is enough for both
    private static readonly SearchValues<char> searchOperators = SearchValues.Create("+-<>()~*\"@");

    public async Task<Board> CreateBoardAsync(
        string? name,
        bool isSearchable,
        CancellationToken cancellationToken)
    {
        var board = NewBoard(name, isSearchable);

        await repository.CreateBoardAsync(board, cancellationToken);

        return board;
    }

    // the drawing as it is now, without its history: no deleted elements and no
    // snapshots
    public async Task<Board> CopyBoardAsync(
        Guid boardId,
        string? name,
        bool isSearchable,
        CancellationToken cancellationToken)
    {
        var newBoard = NewBoard(name, isSearchable);

        // from memory, because the newest changes may not be in the database yet
        var boardScene = await GetSceneAsync(boardId, cancellationToken);

        List<ElementEntry> elements = [.. boardScene.Elements.Where(e => !e.IsDeleted)];

        await repository.CopyBoardAsync(boardId, newBoard, elements, cancellationToken);

        return newBoard;
    }

    public async Task<Board> GetBoardAsync(Guid boardId, CancellationToken cancellationToken)
    {
        return await repository.GetBoardAsync(boardId, cancellationToken)
            ?? throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the board.");
    }

    // a board in memory needs no query, which keeps reconnect storms off the database
    public async Task EnsureBoardExistsAsync(Guid boardId, CancellationToken cancellationToken)
    {
        if (boardRegistry.IsInMemory(boardId))
            return;

        await GetBoardAsync(boardId, cancellationToken);
    }

    public async Task<Board> UpdateBoardAsync(
        Guid boardId,
        string? name,
        bool? isSearchable,
        CancellationToken cancellationToken)
    {
        if (name == null && isSearchable == null)
        {
            throw new ProblemException(
                HttpStatusCode.BadRequest,
                "Nothing to update. Send name, isSearchable or both.");
        }

        var boardName = name == null ? null : EnsureBoardName(name);

        var board = await GetBoardAsync(boardId, cancellationToken);

        board.Name = boardName ?? board.Name;

        board.IsSearchable = isSearchable ?? board.IsSearchable;

        board.LastActivityAt = timeProvider.GetUtcNow();

        var updated = await repository.UpdateBoardAsync(
            boardId,
            board.Name,
            board.IsSearchable,
            board.LastActivityAt,
            cancellationToken);

        if (!updated)
            throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the board.");

        boardBroadcaster.SendBoardUpdated(board);

        return board;
    }

    // nobody can open the board any more, but it stays in the database for
    // Maintenance:DeletedBoardRetentionDays (docs/architecture.md D18)
    public async Task DeleteBoardAsync(Guid boardId, CancellationToken cancellationToken)
    {
        if (!await repository.MarkDeletedAsync(boardId, timeProvider.GetUtcNow(), cancellationToken))
            throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the board.");

        await boardRegistry.MarkDeletedAsync(boardId);

        boardBroadcaster.SendBoardDeleted(boardId);
    }

    public async Task<BoardSearchResult> SearchBoardsAsync(
        string? query,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken)
    {
        var words = EnsureSearchWords(query);

        var (pageNumber, size) = EnsurePaging(page, pageSize);

        var boards = await repository.SearchBoardsAsync(
            words,
            (pageNumber - 1) * size,
            size,
            cancellationToken);

        return new BoardSearchResult(boards, pageNumber, size);
    }

    // loads the board into memory if it is not there yet
    public async Task<BoardScene> GetSceneAsync(Guid boardId, CancellationToken cancellationToken)
    {
        var outcome = await boardRegistry.OpenAsync(boardId, cancellationToken);

        return outcome switch
        {
            BoardSession boardSession => boardSession.GetScene(),
            BoardNotFound => throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the board."),
            ServerBusy => throw new ProblemException(
                HttpStatusCode.ServiceUnavailable,
                "The server has no memory left for this board. Try again later.")
        };
    }

    // returns the trimmed name
    public static string EnsureBoardName(string? name)
    {
        var trimmed = name?.Trim() ?? "";

        if (trimmed.Length == 0)
            throw ValidationFailed("name", "name is required.");

        if (trimmed.Length > MAX_NAME_LENGTH)
            throw ValidationFailed("name", $"name must be at most {MAX_NAME_LENGTH} characters.");

        return trimmed;
    }

    // docs/architecture.md 8, board-name search: operators become spaces, so
    // "real-time" searches for "real" and "time", as both databases index it
    public static IReadOnlyList<string> EnsureSearchWords(string? query)
    {
        var trimmed = query?.Trim() ?? "";

        if (trimmed.Length > MAX_QUERY_LENGTH)
            throw ValidationFailed("q", $"q must be at most {MAX_QUERY_LENGTH} characters.");

        var cleaned = string.Create(
            trimmed.Length,
            trimmed,
            (span, source) =>
            {
                for (var i = 0; i < source.Length; i++)
                {
                    span[i] = searchOperators.Contains(source[i]) ? ' ' : source[i];
                }
            });

        string[] words = cleaned.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
            throw ValidationFailed("q", "q must contain at least one word.");

        return words;
    }

    // returns the page number and size, with the defaults filled in
    public static (int Page, int PageSize) EnsurePaging(int? page, int? pageSize)
    {
        var pageNumber = page ?? 1;

        var size = pageSize ?? DEFAULT_PAGE_SIZE;

        if (pageNumber is < 1 or > MAX_PAGE)
            throw ValidationFailed("page", $"page must be between 1 and {MAX_PAGE}.");

        if (size is < 1 or > MAX_PAGE_SIZE)
            throw ValidationFailed("pageSize", $"pageSize must be between 1 and {MAX_PAGE_SIZE}.");

        return (pageNumber, size);
    }

    private Board NewBoard(string? name, bool isSearchable)
    {
        var boardName = EnsureBoardName(name);

        var now = timeProvider.GetUtcNow();

        return new Board
        {
            Id = Guid.CreateVersion7(now),
            Name = boardName,
            IsSearchable = isSearchable,
            CreatedAt = now,
            UpdatedAt = now,
            LastActivityAt = now
        };
    }

    private static ProblemException ValidationFailed(string key, string message)
    {
        Dictionary<string, List<string>> errors = new() { [key] = [message] };

        return new ProblemException(HttpStatusCode.BadRequest, "Validation failed", errors);
    }
}