namespace InkYard.Infra.Repositories.MySql;

public sealed class MySqlBoardFileSql : IBoardFileSql
{
    public string InsertFile => """
        INSERT INTO BoardFiles (BoardId, FileId, MimeType, Size, Data, CreatedAt)
        VALUES (@boardId, @fileId, @mimeType, @size, @data, @createdAt);
        """;

    public string RenewFile => """
        UPDATE BoardFiles
        SET CreatedAt = @now
        WHERE BoardId = @boardId AND FileId = @fileId;
        """;

    // no table alias: MariaDB 11.4 does not accept one in a single-table DELETE
    public string DeleteOrphanFiles => """
        DELETE FROM BoardFiles
        WHERE BoardId = @boardId
            AND CreatedAt < @cutoff
            AND NOT EXISTS (
                SELECT 1
                FROM BoardElements e
                WHERE e.BoardId = BoardFiles.BoardId AND e.FileId = BoardFiles.FileId)
            AND NOT EXISTS (
                SELECT 1
                FROM BoardSnapshots s
                INNER JOIN BoardSnapshotFiles sf ON sf.SnapshotId = s.Id
                WHERE s.BoardId = BoardFiles.BoardId AND sf.FileId = BoardFiles.FileId)
        LIMIT @limit;
        """;

    // SUM returns DECIMAL on MySQL; the cast keeps it a 64-bit integer
    public string SelectTotalFileBytes => """
        SELECT CAST(COALESCE(SUM(Size), 0) AS SIGNED)
        FROM BoardFiles
        WHERE BoardId = @boardId;
        """;

    public string SelectFile => """
        SELECT f.BoardId, f.FileId, f.MimeType, f.Data, f.CreatedAt
        FROM BoardFiles f
        INNER JOIN Boards b ON b.Id = f.BoardId
        WHERE f.BoardId = @boardId AND f.FileId = @fileId AND b.DeletedAt IS NULL;
        """;
}
