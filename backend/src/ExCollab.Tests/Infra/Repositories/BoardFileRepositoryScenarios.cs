namespace ExCollab.Tests.Infra.Repositories;

// file behaviour every database must share; SQLite and MySQL tests run the same scenarios
public static class BoardFileRepositoryScenarios
{
    public static BoardFile NewFile(
        Guid boardId,
        string fileId,
        int size = 300) => new()
    {
        BoardId = boardId,
        FileId = fileId,
        MimeType = "image/png",
        Data = [.. Enumerable.Range(0, size).Select(i => (byte)i)],
        CreatedAt = T0
    };

    public static async Task FileRoundTripsInUtcAsync(
        IBoardRepository boardRepository,
        IBoardFileRepository fileRepository)
    {
        var board = await CreateBoardAsync(boardRepository);

        var file = NewFile(board.Id, "file-1");

        Assert.True(await fileRepository.InsertFileAsync(file, CancellationToken.None));

        var stored = await fileRepository.GetFileAsync(board.Id, "file-1", CancellationToken.None);

        Assert.NotNull(stored);

        Assert.Equal(file.Data, stored.Data);

        Assert.Equal("image/png", stored.MimeType);

        Assert.Equal(T0, stored.CreatedAt);

        Assert.Equal(TimeSpan.Zero, stored.CreatedAt.Offset);
    }

    public static async Task DuplicateFileKeepsTheFirstAsync(
        IBoardRepository boardRepository,
        IBoardFileRepository fileRepository)
    {
        var board = await CreateBoardAsync(boardRepository);

        var first = NewFile(board.Id, "file-1", size: 10);

        Assert.True(await fileRepository.InsertFileAsync(first, CancellationToken.None));

        var second = NewFile(board.Id, "file-1", size: 20);

        Assert.False(await fileRepository.InsertFileAsync(second, CancellationToken.None));

        var stored = await fileRepository.GetFileAsync(board.Id, "file-1", CancellationToken.None);

        Assert.Equal(first.Data, stored?.Data);
    }

    public static async Task FileIdsAreCaseSensitiveAsync(
        IBoardRepository boardRepository,
        IBoardFileRepository fileRepository)
    {
        var board = await CreateBoardAsync(boardRepository);

        await fileRepository.InsertFileAsync(NewFile(board.Id, "abc"), CancellationToken.None);

        Assert.True(await fileRepository.RenewFileAsync(board.Id, "abc", T0, CancellationToken.None));

        Assert.False(await fileRepository.RenewFileAsync(board.Id, "ABC", T0, CancellationToken.None));

        Assert.True(await fileRepository.InsertFileAsync(NewFile(board.Id, "ABC"), CancellationToken.None));

        Assert.Null(await fileRepository.GetFileAsync(board.Id, "missing", CancellationToken.None));
    }

    public static async Task TotalFileBytesCountsOnlyTheBoardAsync(
        IBoardRepository boardRepository,
        IBoardFileRepository fileRepository)
    {
        var board = await CreateBoardAsync(boardRepository);

        var otherBoard = await CreateBoardAsync(boardRepository);

        Assert.Equal(0, await fileRepository.GetTotalFileBytesAsync(board.Id, CancellationToken.None));

        await fileRepository.InsertFileAsync(NewFile(board.Id, "file-1", size: 100), CancellationToken.None);

        await fileRepository.InsertFileAsync(NewFile(board.Id, "file-2", size: 50), CancellationToken.None);

        await fileRepository.InsertFileAsync(NewFile(otherBoard.Id, "file-1", size: 1000), CancellationToken.None);

        Assert.Equal(150, await fileRepository.GetTotalFileBytesAsync(board.Id, CancellationToken.None));
    }
}
