namespace InkYard.Infra.Repositories.Sqlite;

public sealed class SqliteBoardSnapshotSql : IBoardSnapshotSql
{
    public string SelectBoardIdsToSnapshot => """
        SELECT b.Id
        FROM Boards b
        WHERE b.Id > @afterId
            AND b.DeletedAt IS NULL
            AND EXISTS (SELECT 1 FROM BoardElements e WHERE e.BoardId = b.Id)
            AND NOT EXISTS (SELECT 1 FROM BoardSnapshots s WHERE s.BoardId = b.Id AND s.TakenAt > b.UpdatedAt)
        ORDER BY b.Id
        LIMIT @limit;
        """;

    public string SelectBoardIdsWithMoreSnapshots => """
        SELECT BoardId
        FROM BoardSnapshots
        WHERE BoardId > @afterId
        GROUP BY BoardId
        HAVING COUNT(*) > @snapshotsToKeep
        ORDER BY BoardId
        LIMIT @limit;
        """;

    public string InsertSnapshot => """
        INSERT INTO BoardSnapshots (Id, BoardId, TakenAt, ElementCount, Data)
        VALUES (@snapshotId, @boardId, @takenAt, @elementCount, @data);
        """;

    public string InsertSnapshotFile => """
        INSERT INTO BoardSnapshotFiles (SnapshotId, FileId)
        VALUES (@snapshotId, @fileId);
        """;

    public string SelectSnapshots => """
        SELECT Id, TakenAt, ElementCount
        FROM BoardSnapshots
        WHERE BoardId = @boardId
        ORDER BY TakenAt DESC, Id DESC;
        """;

    public string SelectSnapshot => """
        SELECT Id, BoardId, TakenAt, ElementCount, Data
        FROM BoardSnapshots
        WHERE Id = @snapshotId AND BoardId = @boardId;
        """;

    public string DeleteSnapshot => """
        DELETE FROM BoardSnapshots
        WHERE Id = @snapshotId;
        """;

    public string CopySnapshotFiles => """
        INSERT INTO BoardFiles (BoardId, FileId, MimeType, Size, Data, CreatedAt)
        SELECT @newBoardId, f.FileId, f.MimeType, f.Size, f.Data, @createdAt
        FROM BoardSnapshotFiles sf
        INNER JOIN BoardFiles f ON f.BoardId = @boardId AND f.FileId = sf.FileId
        WHERE sf.SnapshotId = @snapshotId;
        """;
}
