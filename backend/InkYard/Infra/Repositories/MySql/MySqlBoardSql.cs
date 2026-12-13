namespace InkYard.Infra.Repositories.MySql;

public sealed class MySqlBoardSql : IBoardSql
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
        SELECT Id, Name, IsSearchable, CreatedAt, UpdatedAt, LastActivityAt
        FROM Boards
        WHERE IsSearchable = 1 AND DeletedAt IS NULL AND MATCH (Name) AGAINST (@query IN BOOLEAN MODE)
        ORDER BY MATCH (Name) AGAINST (@query IN BOOLEAN MODE) DESC, LastActivityAt DESC
        LIMIT @limit OFFSET @offset;
        """;

    public string SelectElements => """
        SELECT ElementId, Version, VersionNonce, IsDeleted, FileId, Data
        FROM BoardElements
        WHERE BoardId = @boardId;
        """;

    // MySQL applies these assignments left to right and later ones see the new
    // values, so VersionNonce and then Version must come last
    public string UpsertElement => """
        INSERT INTO BoardElements (BoardId, ElementId, Version, VersionNonce, IsDeleted, FileId, Data, UpdatedAt)
        VALUES (@boardId, @elementId, @version, @versionNonce, @isDeleted, @fileId, @data, @updatedAt)
        ON DUPLICATE KEY UPDATE
            IsDeleted = IF(VALUES(Version) > Version OR (VALUES(Version) = Version AND VALUES(VersionNonce) < VersionNonce), VALUES(IsDeleted), IsDeleted),
            FileId = IF(VALUES(Version) > Version OR (VALUES(Version) = Version AND VALUES(VersionNonce) < VersionNonce), VALUES(FileId), FileId),
            Data = IF(VALUES(Version) > Version OR (VALUES(Version) = Version AND VALUES(VersionNonce) < VersionNonce), VALUES(Data), Data),
            UpdatedAt = IF(VALUES(Version) > Version OR (VALUES(Version) = Version AND VALUES(VersionNonce) < VersionNonce), VALUES(UpdatedAt), UpdatedAt),
            VersionNonce = IF(VALUES(Version) > Version OR (VALUES(Version) = Version AND VALUES(VersionNonce) < VersionNonce), VALUES(VersionNonce), VersionNonce),
            Version = IF(VALUES(Version) > Version, VALUES(Version), Version);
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

    public string DeleteTombstones => """
        DELETE FROM BoardElements
        WHERE BoardId = @boardId AND IsDeleted = 1 AND UpdatedAt < @cutoff
        LIMIT @limit;
        """;

    public string DeleteStaleBoard => """
        DELETE FROM Boards
        WHERE Id = @boardId AND (LastActivityAt < @unusedSince OR DeletedAt < @deletedBefore);
        """;
}
