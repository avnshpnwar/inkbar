namespace ExCollab.Infra.Repositories.Sqlite;

public sealed class SqliteBoardFileSql : IBoardFileSql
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

    public string SelectTotalFileBytes => """
        SELECT COALESCE(SUM(Size), 0)
        FROM BoardFiles
        WHERE BoardId = @boardId;
        """;

    public string SelectFile => """
        SELECT BoardId, FileId, MimeType, Data, CreatedAt
        FROM BoardFiles
        WHERE BoardId = @boardId AND FileId = @fileId;
        """;
}
