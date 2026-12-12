---
name: add-db-migration
description: Add a database schema change to ExCollab as a numbered SQL migration for every supported database (Infra/Migrations/<Db>/NNN_Name.sql). Use when the user asks for a new table, column, index, constraint or any schema change, or mentions migrations.
---

# Add a database migration

Read `docs/architecture.md` section 8 (data model) first. A schema change
that is not described there needs the user's approval and a doc update in the
same change.

## How the migrator works

`Infra/Utils/Migrators/DatabaseMigrator` runs at startup
(`app.MigrateDatabaseAsync()` in `Program.cs`):

1. It checks that every folder under `Infra/Migrations/` holds the **same file
   names**. A migration added for one database only stops the app at startup.
2. It takes the dialect's lock (MySQL `GET_LOCK`, none on SQLite).
3. It applies each file not yet in `ExCollabMigrations`, in ordinal name
   order: it splits the file on `;`, runs each statement in one transaction
   and records the file name.

## Rules

- **Never edit, rename or delete a migration that has been committed.** It
  may already be applied somewhere. Fix mistakes with a new migration.
- **File name**: next free three-digit number plus a PascalCase name,
  identical in every folder: `002_AddBoardFilesHash.sql` in both
  `Infra/Migrations/MySql/` and `Infra/Migrations/Sqlite/`.
- **No `;` except between statements.** The splitter is naive: no `;` inside
  string literals or comments, no triggers, no stored procedures,
  no `DELIMITER`.
- **MySQL commits DDL implicitly**, so the migrator's transaction cannot undo
  a half-applied MySQL migration. Keep one concern per file, use
  `IF NOT EXISTS` / `IF EXISTS` where MySQL supports it, and put risky
  statements first.
- **Types** (keep both databases consistent with section 8):

| Meaning | MySQL | SQLite |
|---|---|---|
| id (Guid as text) | `CHAR(36) CHARACTER SET ascii COLLATE ascii_bin` | `TEXT` |
| Excalidraw id (case-sensitive) | `VARCHAR(n) CHARACTER SET ascii COLLATE ascii_bin` | `TEXT` |
| user text | `VARCHAR(n)` (table default utf8mb4) | `TEXT` |
| flag | `TINYINT(1)` | `INTEGER` |
| counter / nonce | `INT` / `BIGINT` | `INTEGER` |
| timestamp (UTC) | `DATETIME(3)` (never `TIMESTAMP`) | `DATETIME` |
| bytes | `MEDIUMBLOB` / `LONGBLOB` | `BLOB` |

- Timestamp defaults (`UTC_TIMESTAMP(3)`, `CURRENT_TIMESTAMP`) are only a
  safety net. The app writes every timestamp.
- MySQL tables end with `ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;` like
  `001_Init.sql`. Indexes may be inline in MySQL; SQLite needs a separate
  `CREATE INDEX IF NOT EXISTS`.
- Child tables reference their board with `ON DELETE CASCADE`. SQLite
  enforces it only with `Foreign Keys=True`, which `DatabaseExtension` always
  sets.
- **SQLite `ALTER TABLE`** can add a column, but not change or drop
  constraints. For those, create a new table, copy, drop, rename, all in the
  same file.
- A new searchable text column on SQLite also needs the FTS5 table and the
  sync in `SqliteBoardSearchDialect`.
- `001_Init.sql` is the baseline. Read it before writing the next file.

## Steps

1. Write `NNN_Name.sql` for every database folder.
2. Update `docs/architecture.md` section 8.
3. Change row DTOs, `I<Thing>Sql` and repositories that read or write the
   new columns (see the `add-repository-method` skill).
4. Tests: `DatabaseMigratorTests` already checks that migrating twice applies
   each file once. Add a repository test for the behaviour the change
   enables, and run the MySQL tests against the dev container (see the
   `add-tests` skill).
5. Verify: `dotnet test backend/src/ExCollab.slnx` with `EXCOLLAB_TEST_MYSQL`
   set. The `.sql` files are copied to the output by the `Content` item in
   `ExCollab.csproj`, so no project change is needed.
