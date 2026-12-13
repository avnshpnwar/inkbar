namespace InkYard.Infra.Repositories.Sqlite;

public sealed class SqliteBoardSql : IBoardSql
{
    public string InsertBoard => """
        INSERT INTO Boards (Id, Name, IsSearchable, CreatedAt, UpdatedAt, LastActivityAt)
        VALUES (@boardId, @name, @isSearchable, @createdAt, @updatedAt, @lastActivityAt);
        """;

    public string SelectBoard => """
        SELECT Id, Name, IsSearchable, CreatedAt, UpdatedAt, LastActivityAt
        FROM Boards
        WHERE Id = @boardId AND DeletedAt IS NULL;
        """;

    public string UpdateBoard => """
        UPDATE Boards
        SET Name = @name, IsSearchable = @isSearchable, LastActivityAt = @now
        WHERE Id = @boardId AND DeletedAt IS NULL;
        """;

    public string UpdateDeletedAt => """
        UPDATE Boards
        SET DeletedAt = @now
        WHERE Id = @boardId AND DeletedAt IS NULL;
        """;

    public string UpdateLastActivity => """
        UPDATE Boards
        SET LastActivityAt = @now
        WHERE Id = @boardId AND LastActivityAt < @staleBefore AND DeletedAt IS NULL;
        """;

    public string UpdateContentTime => """
        UPDATE Boards
        SET UpdatedAt = @now, LastActivityAt = @now
        WHERE Id = @boardId;
        """;

    public string SelectSearch => """
        SELECT b.Id, b.Name, b.IsSearchable, b.CreatedAt, b.UpdatedAt, b.LastActivityAt
        FROM BoardNameSearch s
        INNER JOIN Boards b ON b.Id = s.BoardId
        WHERE BoardNameSearch MATCH @query AND b.IsSearchable = 1 AND b.DeletedAt IS NULL
        ORDER BY bm25(BoardNameSearch), b.LastActivityAt DESC
        LIMIT @limit OFFSET @offset;
        """;

    public string SelectElements => """
        SELECT ElementId, Version, VersionNonce, IsDeleted, FileId, Data
        FROM BoardElements
        WHERE BoardId = @boardId;
        """;

    public string UpsertElement => """
        INSERT INTO BoardElements (BoardId, ElementId, Version, VersionNonce, IsDeleted, FileId, Data, UpdatedAt)
        VALUES (@boardId, @elementId, @version, @versionNonce, @isDeleted, @fileId, @data, @updatedAt)
        ON CONFLICT (BoardId, ElementId) DO UPDATE SET
            Version = excluded.Version,
            VersionNonce = excluded.VersionNonce,
            IsDeleted = excluded.IsDeleted,
            FileId = excluded.FileId,
            Data = excluded.Data,
            UpdatedAt = excluded.UpdatedAt
        WHERE excluded.Version > BoardElements.Version
            OR (excluded.Version = BoardElements.Version AND excluded.VersionNonce < BoardElements.VersionNonce);
        """;

    // runs after the new board has its elements
    public string CopyFiles => """
        INSERT INTO BoardFiles (BoardId, FileId, MimeType, Size, Data, CreatedAt)
        SELECT @newBoardId, f.FileId, f.MimeType, f.Size, f.Data, @createdAt
        FROM BoardFiles f
        WHERE f.BoardId = @boardId
            AND EXISTS (
                SELECT 1
                FROM BoardElements e
                WHERE e.BoardId = @newBoardId AND e.FileId = f.FileId);
        """;

    public string SelectBoardIds => """
        SELECT Id
        FROM Boards
        WHERE Id > @afterId
        ORDER BY Id
        LIMIT @limit;
        """;

    public string SelectStaleBoardIds => """
        SELECT Id
        FROM Boards
        WHERE (LastActivityAt < @unusedSince OR DeletedAt < @deletedBefore) AND Id > @afterId
        ORDER BY Id
        LIMIT @limit;
        """;

    // SQLite is built without DELETE ... LIMIT
    public string DeleteTombstones => """
        DELETE FROM BoardElements
        WHERE rowid IN (
            SELECT rowid
            FROM BoardElements
            WHERE BoardId = @boardId AND IsDeleted = 1 AND UpdatedAt < @cutoff
            LIMIT @limit);
        """;

    public string DeleteStaleBoard => """
        DELETE FROM Boards
        WHERE Id = @boardId AND (LastActivityAt < @unusedSince OR DeletedAt < @deletedBefore);
        """;
}
