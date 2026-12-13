CREATE TABLE IF NOT EXISTS Boards (
    Id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    Name VARCHAR(100) CHARACTER SET utf8mb4 NOT NULL,
    IsSearchable TINYINT(1) NOT NULL DEFAULT 1,
    CreatedAt DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    UpdatedAt DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    LastActivityAt DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    DeletedAt DATETIME(3) NULL,
    CONSTRAINT pk_boards PRIMARY KEY (Id),
    INDEX idx_boards_lastactivityat (LastActivityAt),
    INDEX idx_boards_deletedat (DeletedAt),
    FULLTEXT INDEX ft_boards_name (Name)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

CREATE TABLE IF NOT EXISTS BoardElements (
    BoardId CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    ElementId VARCHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    Version INT NOT NULL,
    VersionNonce BIGINT NOT NULL,
    IsDeleted TINYINT(1) NOT NULL,
    FileId VARCHAR(128) CHARACTER SET ascii COLLATE ascii_bin NULL,
    Data MEDIUMBLOB NOT NULL,
    UpdatedAt DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    CONSTRAINT pk_boardelements PRIMARY KEY (BoardId, ElementId),
    INDEX idx_boardelements_fileid (BoardId, FileId),
    CONSTRAINT fk_boardelements_board FOREIGN KEY (BoardId) REFERENCES Boards (Id) ON DELETE CASCADE
) ENGINE = InnoDB;

CREATE TABLE IF NOT EXISTS BoardFiles (
    BoardId CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    FileId VARCHAR(128) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    MimeType VARCHAR(100) CHARACTER SET ascii NOT NULL,
    Size INT NOT NULL,
    Data MEDIUMBLOB NOT NULL,
    CreatedAt DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    CONSTRAINT pk_boardfiles PRIMARY KEY (BoardId, FileId),
    CONSTRAINT fk_boardfiles_board FOREIGN KEY (BoardId) REFERENCES Boards (Id) ON DELETE CASCADE
) ENGINE = InnoDB;

CREATE TABLE IF NOT EXISTS BoardSnapshots (
    Id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    BoardId CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    TakenAt DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    ElementCount INT NOT NULL,
    Data LONGBLOB NOT NULL,
    CONSTRAINT pk_boardsnapshots PRIMARY KEY (Id),
    INDEX idx_boardsnapshots_board_takenat (BoardId, TakenAt),
    CONSTRAINT fk_boardsnapshots_board FOREIGN KEY (BoardId) REFERENCES Boards (Id) ON DELETE CASCADE
) ENGINE = InnoDB;

CREATE TABLE IF NOT EXISTS BoardSnapshotFiles (
    SnapshotId CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    FileId VARCHAR(128) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    CONSTRAINT pk_boardsnapshotfiles PRIMARY KEY (SnapshotId, FileId),
    CONSTRAINT fk_boardsnapshotfiles_snapshot FOREIGN KEY (SnapshotId) REFERENCES BoardSnapshots (Id) ON DELETE CASCADE
) ENGINE = InnoDB;
