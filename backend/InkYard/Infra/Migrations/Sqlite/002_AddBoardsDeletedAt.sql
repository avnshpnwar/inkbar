ALTER TABLE Boards ADD COLUMN DeletedAt DATETIME NULL;

CREATE INDEX IF NOT EXISTS idx_boards_deletedat ON Boards (DeletedAt);
