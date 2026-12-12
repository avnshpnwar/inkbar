---
name: add-repository-method
description: Add or change a database query in ExCollab (a new IBoardRepository / I<Thing>Repository method, new SQL, a new row DTO) the AOT-safe way, with SQL for every supported database. Use when the user asks for a new query, a repository method, a change to existing SQL, paging, a new column read, or any Dapper code.
---

# Add a repository method

Read `AGENTS.md` ("Database support", "Native AOT rules" 3) and the data model
in `docs/architecture.md` section 8 first. A schema change also needs the
`add-db-migration` skill.

## The parts and where they live

| Part | File | Holds |
|---|---|---|
| Port | `Core/Plugins/I<Thing>Repository.cs` | the method signature, in Core types only |
| SQL contract | `Infra/Repositories/I<Thing>Sql.cs` | one `string` property per statement |
| SQL text | `Infra/Repositories/<Db>/<Db><Thing>Sql.cs` | one class per database (today `MySql`, `Sqlite`) |
| Shared code | `Infra/Repositories/<Thing>Repository.cs` | connection, transaction, retry, mapping; **no SQL text** |
| Row DTO | `Infra/Repositories/<Entity>Row.cs` | `[DapperAot] internal sealed class <Entity>Row` with `To<Entity>()` |

The repository class never checks which database it talks to. If a statement
differs between databases, the difference goes in the `<Db><Thing>Sql`
classes. If behaviour (not only text) differs, add a small per-database
interface like `IBoardSearchDialect`, implemented per database and
registered in the `switch` in `Extensions/DatabaseExtension.cs`.

## Steps

1. **Port method** in `Core/Plugins/I<Thing>Repository.cs`. Core types only:
   `Guid`, `DateTimeOffset`, entities from `Core/Entities`, models from
   `Core/Models`. No `DbConnection`, no row types. `CancellationToken
   cancellationToken` is the last parameter.

2. **SQL property** in `I<Thing>Sql`, then the text in **every**
   `<Db><Thing>Sql` class as a raw string literal:

```csharp
public string SelectStaleBoards => """
    SELECT Id
    FROM Boards
    WHERE LastActivityAt < @cutoff
    LIMIT @limit;
    """;
```

   - Parameter names are camelCase and **identical across databases**.
     `BoardSqlTests.EveryDatabaseUsesTheSameParameters` fails otherwise; add
     the new property to its `GetStatements` list.
   - Times are parameters computed in code from `TimeProvider`. Never
     `NOW()`, `UTC_TIMESTAMP()` or `CURRENT_TIMESTAMP` in a query.
   - Column aliases match the row DTO property names (`AS MinTokenSize`).
   - MySQL `ON DUPLICATE KEY UPDATE` assigns left to right: a column that a
     later `IF(...)` compares against is assigned **last**. Use `VALUES(x)`,
     not the `AS new` alias, because MariaDB lacks the alias.

3. **Repository method** in `<Thing>Repository` (it has `[DapperAot]`):

```csharp
public async Task<IReadOnlyList<Guid>> GetStaleBoardIdsAsync(
    DateTimeOffset cutoff,
    int limit,
    CancellationToken cancellationToken)
{
    using TimeIt timeIt = new("BoardRepository:GetStaleBoardIds", logger);

    await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

    var ids = await connection.QueryAsync<string>(
        boardSql.SelectStaleBoards,
        new { cutoff = cutoff.UtcDateTime, limit });

    return [.. ids.Select(Guid.Parse)];
}
```

   - `TimeIt` named `"<Class>:<Method>"` on every public method.
   - Parameters are an anonymous object. Ids go as **text**
     (`boardId.ToString()`): SQLite would store a `Guid` as a BLOB.
     `DateTimeOffset` goes as `.UtcDateTime`.
   - **Blobs**: Dapper.AOT 1.1.0 expands a `byte[]` parameter like a list.
     Pass it as `data = (object)bytes`. Reading into a `byte[]` row property
     works.
   - Do not use `CommandDefinition` (DAP057, falls back to reflection). The
     token goes to `OpenConnectionAsync`, `BeginTransactionAsync` and
     `CommitAsync`.
   - Several statements that must succeed together share one transaction.
     Roll back in `catch` with `CancellationToken.None`, then `throw;`.
   - Retry only where a deadlock or lock timeout is plausible (bulk writes),
     with a plain `for` loop and
     `catch (DbException ex) when (attempt < MAX_ATTEMPTS && dbErrorClassifier.IsRetryable(ex))`.
     The whole transaction is retried, never one statement.
   - The repository is a **singleton**: no state in fields, except caches
     that are safe to fill twice (see `MySqlBoardSearchDialect`).

4. **Row DTO** (only when a query returns several columns):

```csharp
[DapperAot]
internal sealed class BoardRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public Board ToBoard() => new()
    {
        Id = Id,
        Name = Name,
        CreatedAt = AsUtc(CreatedAt)
    };
}
```

   - Timestamps are read as `DateTime` and marked UTC with
     `DateTime.SpecifyKind(value, DateTimeKind.Utc)` before becoming
     `DateTimeOffset`. Neither driver marks them itself.
   - Never map straight to an entity, to `dynamic` or to a tuple.

5. **Global usings**: a new namespace goes into `Global.cs`.

## Tests

- A behaviour that must hold on every database goes into
  `ExCollab.Tests/Infra/Repositories/BoardRepositoryScenarios.cs` as a
  `public static async Task <Name>Async(IBoardRepository repository)`, plus a
  one-line forwarder in `BoardRepositoryTests` (`[Fact]`, SQLite) and in
  `MySql/MySqlBoardRepositoryTests` (`[MySqlFact]`).
- SQLite-only or error-path cases (retry via `FlakyDataSource`, cascades)
  go only in `BoardRepositoryTests`.
- Run the MySQL tests too (see the `add-tests` skill): SQLite accepts SQL that
  MySQL rejects, and the reverse.

## Verify

`dotnet test backend/src/ExCollab.slnx` with `EXCOLLAB_TEST_MYSQL` set, then
the `aot-check` skill (new Dapper calls) and the `style-check` skill.
