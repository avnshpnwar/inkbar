namespace InkYard.Infra.Repositories.Sqlite;

public sealed class SqliteBoardFileSql : IBoardFileSql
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

    // SQLite is built without DELETE ... LIMIT
    public string DeleteOrphanFiles => """
        DELETE FROM BoardFiles
        WHERE rowid IN (
            SELECT f.rowid
            FROM BoardFiles f
            WHERE f.BoardId = @boardId
                AND f.CreatedAt < @cutoff
                AND NOT EXISTS (
                    SELECT 1
                    FROM BoardElements e
                    WHERE e.BoardId = f.BoardId AND e.FileId = f.FileId)
                AND NOT EXISTS (
                    SELECT 1
                    FROM BoardSnapshots s
                    INNER JOIN BoardSnapshotFiles sf ON sf.SnapshotId = s.Id
                    WHERE s.BoardId = f.BoardId AND sf.FileId = f.FileId)
            LIMIT @limit);
        """;

    public string SelectTotalFileBytes => """
        SELECT COALESCE(SUM(Size), 0)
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
