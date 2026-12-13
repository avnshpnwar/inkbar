---
name: add-db-provider
description: Add support for another database (for example PostgreSQL or SQL Server) to InkYard without changing existing classes, by adding per-database SQL, dialects, migrations, one enum value and one case in DatabaseExtension. Use when the user asks to support a new database, driver or provider.
---

# Add a database provider

InkYard follows open/closed for databases: a new provider means **new
classes, a migrations folder, one enum value and one `case`**. If an existing
shared class (`BoardRepository`, `DatabaseMigrator`, a Core type) seems to
need a change, stop and tell the user. It usually means a per-database
interface is missing.

## 0. Before writing code

- **Driver**: it must be trimming/AOT compatible (`IsAotCompatible` in the
  package, or documented as AOT safe) and provide a `DbDataSource`. If it is
  not, stop and tell the user (`AGENTS.md`, Native AOT rule 7).
- **Full-text search**: decide with the user how the database meets
  `docs/architecture.md` D15 (start of a word, every word required, the
  database's own defaults). Document the decision in section 8 before
  coding.
- Check `docs/architecture.md` section 10 (database extensibility) and agree
  the scope with the user.

## 1. Parts to add (`<Db>` = `Postgres`, `SqlServer`, ...)

| Interface | New class | Notes |
|---|---|---|
| `DatabaseProvider` enum | `<Db>` value | case-insensitive binding comes for free |
| `IBoardSql` (and every other `I<Thing>Sql`) | `Infra/Repositories/<Db>/<Db>BoardSql.cs` | same parameter names as the others |
| `IBoardSearchDialect` | `Infra/Repositories/<Db>/<Db>BoardSearchDialect.cs` | builds the query, where each word matches the start of a word; always returns one. `SyncNameAsync` and `RemoveNameAsync` are no-ops unless search needs a side table |
| `IDbErrorClassifier` | `Infra/Repositories/<Db>/<Db>DbErrorClassifier.cs` | `IsRetryable`: only deadlocks and lock timeouts. `IsDuplicateKey`: a primary-key or unique violation, never a foreign-key failure. Both match the driver's error code |
| `IMigrationDialect` | `Infra/Utils/Migrators/<Db>MigrationDialect.cs` | `FolderName = "<Db>"`, journal table `InkYardMigrations (Id, Name UNIQUE, AppliedAt)`, a cross-process lock if several app instances can start at once |
| Migrations | `Infra/Migrations/<Db>/` | **every** existing file name, same schema meaning (see `add-db-migration`) |

Members that implement an interface stay instance members, even without
instance state (CS0736). Keep the folders above: `.editorconfig` turns off
the editor's "can be static" hint (CA1822) only in `Infra/Repositories/` and
`Infra/Utils/Migrators/`.

## 2. Wire it

One `case` in `Extensions/DatabaseExtension.cs`, shaped like the others:

```csharp
case DatabaseProvider.Postgres:
    services.AddSingleton<DbDataSource>(_ => NpgsqlDataSource.Create(connectionString));
    services.AddSingleton<IBoardSql, PostgresBoardSql>();
    services.AddSingleton<IBoardSearchDialect, PostgresBoardSearchDialect>();
    services.AddSingleton<IMigrationDialect, PostgresMigrationDialect>();
    services.AddSingleton<IDbErrorClassifier, PostgresDbErrorClassifier>();
    break;
```

Add the namespaces to `Global.cs` (both projects) and the package to
`InkYard.csproj`.

## 3. Tests

- `DatabaseExtensionTests.ProviderSelectsMatchingImplementations`: a new
  `InlineData` row.
- `BoardSqlTests.EveryDatabaseUsesTheSameParameters`: compare the new SQL
  class too.
- A gated test class like `MySql/MySqlBoardRepositoryTests`, with a
  `<Db>TestDatabase` fake, its own environment variable
  (`INKYARD_TEST_<DB>`) and a `[<Db>Fact]` attribute that skips when it is
  unset. It forwards every `BoardRepositoryScenarios` scenario and adds the
  database's own search behaviour.
- Run them against a real server in a container before calling the work done.

## 4. Docs and image

- `docs/architecture.md`: provider list, search behaviour (section 8),
  configuration table. `AGENTS.md`: the `Database:Provider` line and the
  supported-databases list.
- Build the image and start it with the new provider (see the `aot-check`
  skill): the driver must work in the native binary, not only under JIT.
- Native libraries: if the driver needs one, check that it lands next to the
  binary in `/app` (as `libe_sqlite3.so` does for SQLite).
