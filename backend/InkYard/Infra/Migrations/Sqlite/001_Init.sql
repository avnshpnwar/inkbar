CREATE TABLE IF NOT EXISTS Boards (
    Id TEXT NOT NULL PRIMARY KEY,
    Name TEXT NOT NULL,
    IsSearchable INTEGER NOT NULL DEFAULT 1,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    LastActivityAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    DeletedAt DATETIME NULL
);

CREATE INDEX IF NOT EXISTS idx_boards_lastactivityat ON Boards (LastActivityAt);

CREATE INDEX IF NOT EXISTS idx_boards_deletedat ON Boards (DeletedAt);

CREATE VIRTUAL TABLE IF NOT EXISTS BoardNameSearch USING fts5 (BoardId UNINDEXED, Name);

CREATE TABLE IF NOT EXISTS BoardElements (
    BoardId TEXT NOT NULL,
    ElementId TEXT NOT NULL,
    Version INTEGER NOT NULL,
    VersionNonce INTEGER NOT NULL,
    IsDeleted INTEGER NOT NULL,
    FileId TEXT NULL,
    Data BLOB NOT NULL,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_boardelements PRIMARY KEY (BoardId, ElementId),
    CONSTRAINT fk_boardelements_board FOREIGN KEY (BoardId) REFERENCES Boards (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_boardelements_fileid ON BoardElements (BoardId, FileId);

CREATE TABLE IF NOT EXISTS BoardFiles (
    BoardId TEXT NOT NULL,
    FileId TEXT NOT NULL,
    MimeType TEXT NOT NULL,
    Size INTEGER NOT NULL,
    Data BLOB NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_boardfiles PRIMARY KEY (BoardId, FileId),
    CONSTRAINT fk_boardfiles_board FOREIGN KEY (BoardId) REFERENCES Boards (Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS BoardSnapshots (
    Id TEXT NOT NULL PRIMARY KEY,
    BoardId TEXT NOT NULL,
    TakenAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ElementCount INTEGER NOT NULL,
    Data BLOB NOT NULL,
    CONSTRAINT fk_boardsnapshots_board FOREIGN KEY (BoardId) REFERENCES Boards (Id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_boardsnapshots_board_takenat ON BoardSnapshots (BoardId, TakenAt);

CREATE TABLE IF NOT EXISTS BoardSnapshotFiles (
    SnapshotId TEXT NOT NULL,
    FileId TEXT NOT NULL,
    CONSTRAINT pk_boardsnapshotfiles PRIMARY KEY (SnapshotId, FileId),
    CONSTRAINT fk_boardsnapshotfiles_snapshot FOREIGN KEY (SnapshotId) REFERENCES BoardSnapshots (Id) ON DELETE CASCADE
);
