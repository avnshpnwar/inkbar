ALTER TABLE Boards
    ADD COLUMN DeletedAt DATETIME(3) NULL,
    ADD INDEX idx_boards_deletedat (DeletedAt);
