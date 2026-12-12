namespace ExCollab.Infra.Repositories.MySql;

public sealed class MySqlBoardFileSql : IBoardFileSql
{
    public string InsertFile => """
        INSERT INTO BoardFiles (BoardId, FileId, MimeType, Size, Data, CreatedAt)
        VALUES (@boardId, @fileId, @mimeType, @size, @data, @createdAt);
        """;

    public string CountFile => """
        SELECT COUNT(*)
        FROM BoardFiles
        WHERE BoardId = @boardId AND FileId = @fileId;
        """;

    // SUM returns DECIMAL on MySQL; the cast keeps it a 64-bit integer
    public string SelectTotalFileBytes => """
        SELECT CAST(COALESCE(SUM(Size), 0) AS SIGNED)
        FROM BoardFiles
        WHERE BoardId = @boardId;
        """;

    public string SelectFile => """
        SELECT BoardId, FileId, MimeType, Data, CreatedAt
        FROM BoardFiles
        WHERE BoardId = @boardId AND FileId = @fileId;
        """;
}
