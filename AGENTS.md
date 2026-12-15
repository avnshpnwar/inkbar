# AGENTS.md

Instructions for AI assistants (Claude Code, Codex, GitHub Copilot, Cursor,
opencode, others) writing code in this repository. Code you add must be
indistinguishable from the existing hand-written code. When this file and the
code disagree, follow this file and say so.

This is the only instruction file. `CLAUDE.md` just imports it
(`@AGENTS.md`), so edit this file, never a copy. Task playbooks live in
`.claude/skills/` (see "Skills" below).

## Scope

- Do only what was asked. Do not add files, scripts, tooling, packages or
  code beyond the requested scope, even if they seem helpful.
- Enforce conventions through `backend/.editorconfig` and the standard
  `dotnet` tooling only. Leave anything those cannot express as a guideline.
- When in doubt about scope, ask before acting.
- This repository follows the **Sith Coding Model** (`CONTRIBUTING.md`): the
  user is the master and decides; you are the apprentice and do the work.
  The user is the architect and reviews the code, so keep changes small and
  easy to review, explain the reasons, and say plainly what you did not check.
- Whenever you make changes and realize that this file, a convention or a
  reusable skill in `.claude/skills/` needs to be added or updated, update it in
  the same change, or clearly propose the update, so future sessions stay sharp
  and consistent. This is always in scope. Name every such update in your
  summary. A change to a decision in `docs/` still needs the user's approval
  first (see "Design documents").
- Never commit unless the user explicitly asks you to commit. A request to keep
  changes on a branch is not a request to commit.

## Design documents

- `docs/architecture.md` is the agreed design: decisions (D1–D18),
  requirements, protocol, data model, configuration and build order. Read the
  relevant section before changing behaviour. A change that contradicts it
  needs the user's approval, and then an update of the document.
- `docs/frontend.md` is the same for the frontend: screens, requirements,
  decisions (FD1–FD12) and milestones (F0–F6).
- `docs/operations.md` is the hosting guide. Update it when a setting, the
  image or the way to run it changes.
- In every document, a `docker compose` command names its file with `-f`
  (`dev-compose-sqlite.yml`, `dev-compose-mysql.yml` or `compose.mariadb.yml`),
  so readers always know which stack it runs.
- The repository is `github.com/avnshpnwar/inkbar`. The product, the backend
  and the frontend are all called **Inkbar**: `Inkbar` in prose and code,
  `inkbar` in lowercase names (image, volume, database).
- `docs/requirements-status.md` tracks implementation. When a milestone is
  finished (tests pass, no new IL warnings, `aot-check` and `style-check`
  clean), mark its rows 🟢. Never mark a row done before that. Change the
  same dot in the Status column of `docs/architecture.md` or
  `docs/frontend.md`, so the three never disagree.
- Diagrams in documents are SVG files in `docs/images/`, drawn like
  `how-it-works.svg` (light and dark, gentle animation that stops for
  reduced motion). No Mermaid.
- Hosting documents do not explain how to set up or configure a reverse proxy
  and do not recommend one product. They say only what anything in front of
  Inkbar must allow.

## Project

This is the backend of Inkbar, a self-hosted, real-time collaborative whiteboard
built on the `@excalidraw/excalidraw` npm package. It is an ASP.NET Core 11
minimal API plus a SignalR hub, published with **Native AOT**. There is no
authentication: anyone with a board link joins with a display name.

- Repository layout: `backend/` (this .NET code), `frontend/` (React, see
  "Frontend" below), `deploy/` (nginx config, container entrypoint), `docs/`.
  The `Dockerfile`, `dev-compose-sqlite.yml` (SQLite quick start for users),
  `dev-compose-mysql.yml` (local stack with MySQL only), `.gitignore` and
  `.dockerignore` live at the root, next to `README.md`, `CONTRIBUTING.md` and
  `SECURITY.md`.
- Solution: `backend/Inkbar.slnx`, app in `backend/Inkbar/`, xUnit
  tests in `backend/Inkbar.Tests/`, load test in
  `backend/Inkbar.LoadTest/`.
- Language: C# 15 (the default for `net11.0`). Use its features where they
  make code clearer: `union` / `closed` types for internal outcomes,
  collection expression arguments (`[with(StringComparer.Ordinal)]`), plus
  C# 14 `extension(...)` blocks, the `field` keyword, primary constructors and
  raw string literals. Union types never go on the wire: map them to plain
  DTOs in the Api layer. Declare them `public readonly union X(A, B);` (a
  union is a struct, IDE0250) and switch over them without a discard arm, so
  a new case breaks every switch that misses it.
- `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`,
  `<InvariantGlobalization>true</InvariantGlobalization>`,
  `<PublishAot>true</PublishAot>`, `<ServerGarbageCollector>true</ServerGarbageCollector>`.
- Packages: Microsoft.AspNetCore.OpenApi, Swashbuckle SwaggerUI, Dapper +
  Dapper.AOT, MySqlConnector, Microsoft.Data.Sqlite and
  SQLitePCLRaw.bundle_e_sqlite3.
- `Database:Provider` selects the database: `MySql` (default), `MariaDb` (an
  alias that uses the same driver) or `Sqlite`, case-insensitive.
  `Database:ConnectionString` holds the connection string.
- `CorsOptions:AllowedUrls` lists frontend origins for split deployments. It
  is empty by default, because the shipped image serves frontend and API from
  one origin.

### Commands

```bash
# build (trim/AOT analyzers run because PublishAot=true)
dotnet build backend/Inkbar/Inkbar.csproj

# run all tests (no Docker, network or secrets needed; MySQL tests are skipped)
dotnet test backend/Inkbar.slnx

# dev MySQL 8.4 on localhost:3306 (the user keeps it running; do not stop it)
docker compose -f dev-compose-mysql.yml up -d mysql

# also run the MySQL tests against it (PowerShell: $env:INKBAR_TEST_MYSQL = "...")
INKBAR_TEST_MYSQL="Server=localhost;User ID=root;Password=root" dotnet test backend/Inkbar.slnx

# run locally (profile "http", port 5000, Development, dev MySQL above;
# user-secrets load last and may point it elsewhere)
dotnet run --project backend/Inkbar --launch-profile http

# check style/naming rules from .editorconfig in the build output
dotnet build backend/Inkbar/Inkbar.csproj -p:EnforceCodeStyleInBuild=true

# frontend: dev server on http://localhost:3000, proxies /api and /hubs to port 5000
cd frontend && pnpm install && pnpm dev

# frontend: style, folder rules and types (what CI runs); "pnpm fix" formats
cd frontend && pnpm check

# frontend: tests (no browser or backend needed)
cd frontend && pnpm test

# the real image: frontend + nginx + native AOT backend (Alpine, linux-musl-x64)
docker build -t inkbar .

# local stack with MySQL 8.4
docker compose -f dev-compose-mysql.yml up --build

# outdated packages
dotnet tool restore --tool-manifest backend/dotnet-tools.json && dotnet outdated backend
```

Swagger UI: `/api/swagger`. OpenAPI document: `/api/openapi/v1.json`.

### Runtime shape

- In the image, nginx listens on 8080 and is the only public port. It serves
  the frontend and proxies `/api/`, `/health/` and `/hubs/` to Kestrel, which
  listens on `127.0.0.1:5000`.
- `tini` is the container's first process (PID 1). `deploy/entrypoint.sh`
  starts both processes. On SIGTERM it stops nginx first, then Kestrel, and
  waits for Kestrel so the shutdown flush completes. Do not change that order.
- All HTTP endpoints live under `/api` (route group in `Program.cs`), except
  `/health/live` and `/health/ready`. SignalR hubs live under `/hubs`.

## Architecture: onion layers

```
backend/Inkbar/
├── Core/                  <- inner ring: board logic + use cases (no infrastructure)
│   ├── Entities/          domain entities (Board, BoardSnapshot, BoardFile)
│   ├── Models/            in-memory models (ElementEntry, BoardSession, frames, outcomes)
│   ├── Plugins/           PORTS: interfaces Infra or Api implement
│   │                      (IBoardRepository, IBoardBroadcaster, ...)
│   ├── Services/          use-case services (BoardService, BoardRegistry, ...)
│   ├── Exceptions/        ProblemException (carries HttpStatusCode)
│   └── Utils/             CoreConstants (ExceptionDataKey), TimeIt,
│                          ElementReader, SnapshotCodec
├── Infra/                 <- outer ring: adapters implementing Core/Plugins
│   ├── Repositories/      shared repositories, I<Thing>Sql, IDbErrorClassifier,
│   │                      IBoardSearchDialect, *Row.cs, MySql/ and Sqlite/ parts
│   ├── Migrations/{MySql,Sqlite}/NNN_Name.sql
│   ├── Maintenance/       BackgroundService workers (timers only; logic in Core)
│   └── Utils/             health checks
│       └── Migrators/     DatabaseMigrator, IMigrationDialect, <Db>MigrationDialect
├── Api/                   <- outer ring: HTTP and SignalR adapters
│   ├── Controllers/       *Group.cs: route groups + *ApiHandler static handlers
│   ├── Hubs/              BoardHub, BoardBroadcaster (implements IBoardBroadcaster)
│   ├── Schema/Request|Response/   wire DTOs
│   └── ExceptionHandlers/ GenericExceptionHandler -> ProblemDetails
├── Extensions/            composition root helpers (IServiceCollection / WebApplication extensions)
├── Middlewares/           ASP.NET middleware
├── Program.cs             composition root (DI registrations, pipeline, endpoint mapping)
├── Global.cs              ALL global usings
├── AppConstants.cs        AppConstant (static readonly UPPER_SNAKE strings, hub method names)
├── AppJsonContext.cs      System.Text.Json source-generation context (HTTP and hub payloads)
├── DatabaseProvider.cs    enum for Database:Provider
└── Options.cs             options classes bound from configuration (options classes only)
```

Only the folders that hold code exist. Create a folder from this tree when its
first file arrives.

Dependency rules:

- **Core** does not reference `Infra`, `Api`, SignalR, Dapper, DB drivers or
  `HttpClient`. It talks to the outside only through the interfaces in
  `Core/Plugins`. It may use root-level shared items (`AppJsonContext`,
  `Options.cs`, `AppConstants.cs`).
- **Infra** implements `Core/Plugins` interfaces and may use Core types.
- **Api** calls Core services. It does not call repositories directly. The
  SignalR hub is an Api adapter like the route groups. Core broadcasts through
  the `IBoardBroadcaster` port, which `Api/Hubs/BoardBroadcaster` implements
  with `IHubContext<BoardHub>`.
- **Program.cs / Extensions** wire concrete Infra and Api types to Core
  interfaces.
- A new external dependency gets a new port: an interface in `Core/Plugins`,
  an implementation in `Infra/...` (or `Api/...` for SignalR), and a
  registration in `Program.cs`.
- **Database support** is one shared implementation plus small per-database
  parts: `I<Thing>Sql` (SQL text), `IDbErrorClassifier` (retryable and duplicate-key errors),
  `IMigrationDialect` (migrations table, lock) and `IBoardSearchDialect`
  (full-text query string). `Extensions/DatabaseExtension.cs` holds the
  **only** provider `switch`. Adding a database means new classes, a
  migrations folder, one enum value and one `case`. No existing class changes
  (open/closed).
- **Supported databases today**: MySQL 8.4+ and MariaDB 11.4+ (one driver,
  MySqlConnector, one set of SQL) and SQLite. SQL that works on one can fail
  on another: MariaDB has no `INSERT ... AS new` alias (use `VALUES(x)`),
  MySQL commits DDL implicitly, SQLite stores a `Guid` parameter as a BLOB
  (pass ids as text). Every SQL or migration change is tested on SQLite and
  on the dev MySQL (`INKBAR_TEST_MYSQL`).
- **Full-text search** uses each database's defaults. InnoDB matches nothing
  when a required word is a stopword or under `innodb_ft_min_token_size`,
  so `MySqlBoardSearchDialect` drops those words using the server's own
  settings and list. Never hard-code a stopword list.
- **Workers** in `Infra/Maintenance` own only timers. Their logic lives in Core
  services, so tests drive it with a fake `TimeProvider`.

## Domain rules (mandatory)

1. **Elements are opaque.** The backend reads only `id`, `version`,
   `versionNonce`, `isDeleted` and `fileId` from an Excalidraw element. It
   stores the element's exact UTF-8 bytes and sends them back unchanged. Never
   add a model of Excalidraw's element shape, never rewrite element JSON, and
   never parse fields beyond those five. The same applies to presence,
   viewport and summon payloads: they are opaque and size-limited.
2. **Merge rule** (docs/architecture.md 5.2): a higher `version` wins. On an
   equal `version`, the lower `versionNonce` wins. An identical version and
   nonce is a no-op. Never write a second implementation: use `ElementMerge`.
3. **The server is the source of truth while a board is in memory.** The
   board lock (`System.Threading.Lock`) is held only for CPU work. Never
   await, call the database or broadcast while holding it.
4. **UTC everywhere.** Read time only from the injected `TimeProvider`
   (`timeProvider.GetUtcNow()`). Never call `DateTime.Now`,
   `DateTime.UtcNow` or `DateTimeOffset.UtcNow` directly. The app writes
   every timestamp itself. Time cutoffs are computed in code and passed as SQL
   parameters, never as `NOW()` in SQL. Values read from the database are
   marked `DateTimeKind.Utc`. The API returns ISO 8601 with `Z` or `+00:00`.
5. **Works without the internet.** Once the image is built, Inkbar runs on a
   LAN with no internet access. Neither the backend nor the frontend fetches
   anything from another server at run time: no CDN, web fonts (Excalidraw's
   Google Fonts stay off), telemetry, update checks or external APIs. A
   feature that needs the internet stays switched off. Only building the
   image may download packages.
6. **Limits come from options** (`Collab`, `Residency`, `Files`, ...). Never
   hard-code a size, count or interval that docs/architecture.md lists as
   configuration.

## Native AOT rules (mandatory)

Code must compile without new `IL2xxx`/`IL3xxx` warnings. The analyzers run on
every `dotnet build` because `PublishAot=true`.

1. **JSON is source-generated only.** Every type you serialize or deserialize,
   including HTTP bodies and SignalR hub arguments and return values, needs a
   `[JsonSerializable(typeof(T))]` entry in `AppJsonContext.cs`. The context
   uses `JsonSerializerDefaults.Web`. Always pass the type info explicitly:
   `JsonSerializer.Serialize(x, AppJsonContext.Default.T)`. Never call the
   reflection overloads `Serialize<T>(x)` / `Deserialize<T>(s)`, and never
   use a bare `JsonSerializerOptions`. Types that are **deserialized** use
   `{ get; set; }`, not `init`: the source generator sets every `init`
   property, so a field missing from the JSON becomes `null` instead of its
   default.
2. **SignalR under AOT**: use a plain `Hub` and `IHubContext.SendAsync`.
   Strongly typed hubs (`Hub<T>`) are not supported under Native AOT. Client
   method names are `static readonly` constants in `AppConstant`. Hub methods
   end in `Async` and get their wire name from `[HubMethodName(HUB_...)]`, a
   `const` in `AppConstant`. Payloads the backend must not change are
   `RawJson`. Only the JSON protocol is supported (no MessagePack). The hub protocol gets
   `AppJsonContext` through `JsonHubProtocolOptions`. No streaming hub
   methods with value-type `IAsyncEnumerable<T>` or `ChannelReader<T>`. Hub
   methods return `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>`.
3. **Dapper only through Dapper.AOT.** Put `[DapperAot]` on every repository
   class and every row DTO. Pass parameters as anonymous objects
   (`new { boardId, cutoff }`). Map query results to an
   `internal sealed class XxxRow` with a `ToXxx()` method, not to domain
   entities, `dynamic` or tuples. Dapper.AOT 1.1.0 expands a `byte[]`
   parameter like a list, so pass blobs as `(object)bytes`. Reading a blob
   into a `byte[]` row property works.
4. **No runtime reflection or dynamic code.** Avoid
   `Activator.CreateInstance`, `Type.GetType(string)`, `MakeGenericType`,
   `dynamic`, `Expression.Compile`, `Assembly.Load*`,
   `Enum.GetValues(Type)` (use `Enum.GetValues<T>()`), and reflection-based
   mappers or validators (AutoMapper, FluentValidation's reflection paths,
   MediatR assembly scanning).
5. **Minimal APIs only.** No MVC controllers. Endpoints rely on the Request
   Delegate Generator. Handlers take concrete, known parameter types and
   return `IResult` via `TypedResults`.
6. **Configuration binding** (`Configure<T>`, `.Get<T>()`) relies on the
   configuration-binding source generator. Options are plain classes with
   public get/set properties, no constructor parameters.
7. Before adding a NuGet package to the app, check that it is trimming/AOT
   compatible. If it is not, say so and do not add it. Test-only packages are
   exempt, because tests run under JIT.
8. `InvariantGlobalization` is on. Use `StringComparison.Ordinal` /
   `OrdinalIgnoreCase` / `InvariantCulture*` and do not rely on culture data.
9. Build output reports IL warnings the generators suppress at source
   (`suppressedInSource`) as non-errors, so that is fine. A new unsuppressed
   IL warning is a bug to fix, never something to `#pragma` away.
10. `<EventSourceSupport>true</EventSourceSupport>` stays in `Inkbar.csproj`.
    Native AOT leaves EventSource out by default, and without it `dotnet-counters`
    cannot read the `Inkbar` meter (`Core/Services/BoardMetrics.cs`).

## Naming conventions

`backend/.editorconfig` enforces these rules (IDE1006, reported as
*Information*).

| Symbol | Style | Examples |
|---|---|---|
| Namespaces, classes, records, structs, enums, delegates, unions | PascalCase | `BoardService`, `ElementEntry` |
| Interfaces | `I` + PascalCase | `IBoardRepository`, `IBoardBroadcaster` |
| Type parameters | `T` + PascalCase | `T`, `TState` |
| Methods, properties, events | PascalCase | `ApplyElements`, `LastActivityAt` |
| **Local functions** | PascalCase | `FlushBoardAsync` |
| **`async` methods and local functions** | PascalCase + `Async` suffix | `SaveElementsAsync`, `MigrateAsync` |
| Non-`async` methods returning `Task`/`ValueTask` | also end in `Async` (convention) | `FromBoardAsync` |
| **`const` fields (any accessibility)** | UPPER_SNAKE_CASE | `PROBLEM_CODE`, `MAX_SAVE_ATTEMPTS` |
| **public/internal `static readonly` fields** | UPPER_SNAKE_CASE | `CORS_POLICY`, `HEALTH_READY_TAG` |
| **private fields** (instance, static, readonly) | camelCase, **no `_` prefix** | `stopwatch`, `elements`, `sync` |
| Parameters, primary-constructor parameters, locals, local `const`s | camelCase | `boardId`, `const string sql` |
| Options section name | `const string` in UPPER_SNAKE | `public const string NAME = "Collab";` |
| JSON property names (wire) | camelCase via `[JsonPropertyName]` | `[JsonPropertyName("isSearchable")]` |

Naming vocabulary in this repo:

- Ports: `I<Thing>Repository`, `I<Thing>Service`, `I<Thing>Broadcaster` in
  `Core/Plugins`.
- Adapters: `<Thing>Repository`, `<Thing>Broadcaster`. Per-database parts:
  `<Db><Thing>Sql`, `<Db>DbErrorClassifier`, `<Db>MigrationDialect`,
  `<Db>BoardSearchDialect`.
- Endpoint files: `<Area>Group` (public static, holds `Map<Area>Apis()`) plus
  `<Area>ApiHandler` (internal static, holds the handlers) in the same file.
- Service-registration extensions: `Add<Thing>()`. Startup actions on
  `WebApplication`: `Migrate<Db>DatabaseAsync()`.
- Validators: `Ensure<Thing>(...)`, which throws `ProblemException` and returns
  the validated value if any (`EnsureBoardName`).
- Row DTOs: `<Entity>Row` with `To<Entity>()`. Response factories:
  `From<Entity>Async`.
- Constants classes: `AppConstant`, `ExceptionDataKey`.
- Use full descriptive names (`boardSession`, `createBoardRequest`,
  `migrationName`). One-letter names are fine only for short lambdas
  (`f => f`, `e => e.Version`) and loop indexes.

## Formatting and layout

- 4 spaces, no tabs, **LF line endings for every file** (`.gitattributes`,
  `.editorconfig`), UTF-8 without BOM, Allman braces.
- File-scoped namespace on line 1 matching the folder path:
  `namespace Inkbar.Core.Services;`
- **No `using` directives in individual files.** Every namespace import goes in
  `Global.cs` as `global using ...;`. Keep that list alphabetical, `System.*`
  first. The one exception: `using static <Area>ApiHandler;` placed directly
  after the namespace line in endpoint group files.
- One primary public type per file, named like the file. Small closely related
  types may share a file: row DTOs in `<Entity>Row.cs`, `AppVersion` next to
  `VersionGroup`. `Options.cs` holds only options classes. Enums and other
  types used by options get their own file (`DatabaseProvider.cs`).
- A method or property that does not use instance state is `static` (CA1822).
  This covers private helpers, parsers and pure functions. **Exception:**
  members that implement an interface member (`I<Thing>Sql`,
  `IMigrationDialect`, `IBoardSearchDialect`) stay instance members, because a
  static member cannot implement an interface member (CS0736). The editor
  still flags them, so `.editorconfig` turns CA1822 off in
  `Infra/Repositories/` and `Infra/Utils/Migrators/`. Nothing warns you
  there, so make private helpers in those folders `static` by hand.
- Use `var` when the type is obvious. Explicit types are also fine. Prefer
  target-typed `Type x = new() { ... }` or `var x = new Type { ... }`.
- Collection expressions: `[]`, `[.. items]`, `[with(StringComparer.Ordinal)]`.
- Single-line `if` bodies without braces are allowed **only** for guard
  statements (`throw`, `return`, `continue`, `break`, a single `AddError(...)`
  call). Everything else gets braces.

### Line length (prefer 80, never exceed 120)

- **Prefer 80 columns.**
- A statement that goes past 80 but **fits within 120** stays on **one line**.
  Do not break a string or argument that fits in the next 40 columns.
- A statement that would **pass 120** is broken, with continuation lines
  indented **4 spaces** more than the statement start and **no blank line**
  between them:
  - a call: break after `(` and put **one argument per line**;
  - a long string: split it with `+` so the first line ends near 80.
- A **chain of 2+ calls** (builders, configuration, endpoint mapping, LINQ) is
  written **one call per line** with a leading dot, whatever its length.
- Declarations with several parameters (methods, primary constructors) take
  one parameter per line.
- Raw SQL inside `"""` literals is exempt.

```csharp
// Past 80 but fits in 120: one line.
logger.LogInformation("Loaded board {BoardId} with {ElementCount} elements", boardId, elementCount);

// Call past 120: break after '(' and put one argument per line.
var rows = await connection.QueryAsync<BoardElementRow>(
    boardSql.SelectElements,
    new { boardId });

// String past 120: split with + so the first line ends near 80.
logger.LogWarning("Saving board {BoardId} failed, keeping changes unsaved " +
    "and retrying in {DelaySeconds}s", boardId, delaySeconds);

// Chain of 2+ calls: one call per line, leading dot, even when short.
var corsOptions = configuration
    .GetSection(CorsOptions.NAME)
    .Get<CorsOptions>() ?? new CorsOptions();

// null-coalescing throw past 120: the throw goes on the continuation line.
var board = await repository.GetBoardAsync(boardId, cancellationToken)
    ?? throw new ProblemException(HttpStatusCode.NotFound, "Unable to find the board.");

// Several parameters: one per line, closing paren on the last parameter.
public async Task<Board> RenameBoardAsync(
    Guid boardId,
    string name,
    CancellationToken cancellationToken)
{

// Primary constructor: one dependency per line, base type after the paren.
public class BoardService(
    ILogger<BoardService> logger,
    TimeProvider timeProvider,
    IBoardRepository repository)
{
```

### Vertical spacing

- **One blank line between statements** is the default rhythm, also in
  `Program.cs`, where each `builder.Services.AddXxx()` / `app.UseXxx()` stands
  on its own followed by a blank line.
- No blank line between the continuation lines of one statement.
- Short groups of closely related declarations may sit together without blank
  lines, for example `using var connection` directly followed by
  `using var transaction`.
- One blank line between members. Never two blank lines in a row. No blank
  line right after `{` or right before `}`.
- `return` is preceded by a blank line.

### Comments

- Few comments. Add one only when the reason is not obvious
  (`// a short sleep that a signal can interrupt`).
- Multi-step methods may use numbered step comments: `// 1. Take the unsaved entries`.
- No XML doc comments, no banner comments, no commented-out code.

## Coding patterns to follow

### Dependency injection

- Use primary constructors and the parameters directly. Do not copy them into
  fields.
- Request-bound services are `Scoped`. State that outlives a request (the
  board registry, broadcaster, workers) and stateless adapters are
  `Singleton`. DB data sources are `Singleton`; connections never are.
- `TimeProvider` is registered as `TimeProvider.System`. Inject it wherever
  time is read.
- A singleton background worker resolves scoped services through
  `serviceProvider.CreateScope()`.
- Register everything in `Program.cs`. Put larger registrations in an
  `Extensions/<Thing>Extension.cs` file with a C# 14 extension block:

```csharp
namespace Inkbar.Extensions;

public static class ThingExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddThing(IConfiguration config)
        {
            services.Configure<ThingOptions>(config.GetSection(ThingOptions.NAME));

            return services;
        }
    }
}
```

### Endpoints (Api/Controllers)

```csharp
namespace Inkbar.Api.Controllers;

using static BoardApiHandler;

public static class BoardGroup
{
    extension(IEndpointRouteBuilder app)
    {
        public RouteGroupBuilder MapBoardApis()
        {
            var boardApi = app.MapGroup("/boards").WithTags("Board");

            boardApi
                .MapGet("/{boardId:guid}", (Guid boardId, BoardService boardService, CancellationToken cancellationToken) =>
                    GetBoardAsync(boardId, boardService, cancellationToken))
                .Produces<BoardResponse>(StatusCodes.Status200OK)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .WithName("GetBoard")
                .WithSummary("Get board")
                .WithDescription("Return the board's name, search flag and timestamps.");

            return boardApi;
        }
    }
}

internal static class BoardApiHandler
{
    internal static async Task<IResult> GetBoardAsync(
        Guid boardId,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        var board = await boardService.GetBoardAsync(boardId, cancellationToken);

        var result = await BoardResponse.FromBoardAsync(board);

        return TypedResults.Ok(result);
    }
}
```

- Every endpoint declares `.Produces<...>` for success and each error status,
  plus `.WithName`, `.WithSummary` and `.WithDescription`.
- The route lambda only forwards to the handler. Logic lives in the handler,
  business rules in the Core service.
- Handlers take a `CancellationToken cancellationToken` as the last parameter
  (minimal APIs bind it to `RequestAborted`) and pass it to the Core service.
- Map the group on the `/api` group in `Program.cs` (`api.MapBoardApis();`).
- Request/response DTOs go in `Api/Schema/Request|Response`. Every property has
  `[JsonPropertyName("camelCase")]`. Register each DTO in `AppJsonContext`.
- Responses are built with a static factory on the response type
  (`BoardResponse.FromBoardAsync(board)`).

### Errors

- Throw `ProblemException(HttpStatusCode, message)` for expected failures, or
  `ProblemException(HttpStatusCode, message, errors)` with
  `Dictionary<string, List<string>>` for validation errors. Use JSON-path keys
  such as `"name"` or `"elements[3].id"`.
- `GenericExceptionHandler` turns these into RFC 7807 `ProblemDetails`. Do not
  catch-and-wrap in handlers and do not write error responses manually.
- Hub methods report failures to the caller with the `Error` event
  (`{ code, message }`) as described in docs/architecture.md 7.2. They do not
  throw `ProblemException`.
- Retry with a plain `for` loop and `try`/`catch`. Do not pass the work as a
  `Func`/`Action` to a helper. Never retry a cancelled operation, or an error
  that fails the same way again.
- Check for null with `== null` / `is null` or `?? throw`.

### Logging

- Inject `ILogger<T>`. Use **structured templates** with PascalCase
  placeholders (`{BoardId}`, `{ElementCount}`). Never use string
  interpolation inside log calls.
- Time repository and external calls with `TimeIt`:
  `using TimeIt timeIt = new("BoardRepository:SaveElements", logger);`
- Logging is the default Microsoft console logger that `CreateSlimBuilder`
  registers. Do not add custom formatters or other logging providers.
- Log entries are one line with a UTC timestamp, set only through
  `Logging__Console__FormatterOptions__*` in `Dockerfile` and
  `launchSettings.json`. Change both together.
- Never log element payloads, presence payloads or file contents. Log ids and
  counts.

### Async

- Every I/O call is `async`/`await`. No `.Result`, no `.Wait()`, no
  `async void`.
- Pass the `CancellationToken` down: endpoint handler, Core service,
  repository. Background workers pass their `stoppingToken`. The shutdown
  flush and rollbacks use `CancellationToken.None` so they still run.
- Dispose disposables with `using` / `await using`. The CA2000, CA2213 and
  CA1001 analyzers are warnings.

## Tests (`backend/Inkbar.Tests`)

- Test behaviour that can break: merge and convergence, unsaved-change
  tracking, eviction, limits, seq/delta joins, follow and summon, SQL
  behaviour, search, validation, provider selection. docs/architecture.md
  section 12 lists the required edge cases. Do not chase a coverage number,
  and do not test `Program.cs`, log output, Swagger or plain DTOs.
- A bug fix comes with a test that fails without the fix.
- Folders mirror the app (`Core/Services/BoardSessionTests.cs`). The
  formatting and naming rules of this file apply, and usings go in the test
  project's own `Global.cs`. Test names are PascalCase sentences without
  underscores; async ones end in `Async`.
- Stateful collaborators are hand-written fakes in `Fakes/` (for example an
  in-memory repository). **NSubstitute** is allowed where a fake would be
  boilerplate (for example "the second call throws"); add the package with
  the first test that needs it. Do not use Moq.
- Time-dependent code is tested with `FakeTimeProvider`
  (`Microsoft.Extensions.TimeProvider.Testing`). No test sleeps.
- Repository, migration, API and hub tests run on a real temporary SQLite
  file. MySQL-specific tests run only when the `INKBAR_TEST_MYSQL`
  environment variable holds a connection string; otherwise they are skipped.
- **`ApiFactory` must never run as `Development`.** User-secrets load last there
  and override the test settings, so tests would write to the developer's real
  database.
- Not covered by unit tests: Native AOT (tests run under JIT, so the
  `aot-check` skill and the Docker build are still needed) and load (the
  `Inkbar.LoadTest` project).
- Build the Docker image only when the user asks. It takes minutes; when a
  change needs it, say so instead.

## Frontend (`frontend/`)

React 19, TypeScript 7, Vite, pnpm, MUI with Lucide icons, and
`@excalidraw/excalidraw`. The C# rules above do not apply here.

```
frontend/
├── scripts/copy-fonts.mjs   copies Excalidraw's fonts into public/ (not committed)
├── biome.json               formatter, linter and folder rules
└── src/
    ├── core/                rules: sync, reconnect; ports.ts holds the interfaces
    ├── infra/               SignalR, fetch, localStorage
    ├── features/home|board/ pages with their own components
    ├── ui/                  theme and shared components
    ├── testing/             fakes for the tests, never used by the app
    └── app/                 start-up, routes; creates and connects everything
```

- **Folder rules** (docs/frontend.md section 6) are checked by `pnpm check`:
  `core` uses only itself, `infra` uses `core`, `ui` uses only React and MUI,
  a feature uses `core`, `ui` and itself, `app` uses everything. Never switch a
  rule off to make an import work. Add an interface to `core/ports.ts`. A new
  feature folder needs its own block in `biome.json`.
- **Decisions live in `core`, components only show things.** `core` gets its
  connection, editor and clock from outside, so it is tested without a browser.
- **Tests** (Vitest) are next to the file they test: `liveBoard.test.ts`. New
  behaviour in `core` needs one, and a bug fix needs one that fails without the fix.
  Use the fakes in `src/testing` and move time with `FakeClock`; no test sleeps.
  The name says what a person notices ("sends what was drawn offline after
  reconnecting"), and the test reads from top to bottom without clever helpers.
- **People read this code first.** Choose the plain solution over the clever one,
  and names that need no explanation.
- **Excalidraw** is used only in `features/board`, only through its public API,
  and stays on an exact version: a build from Excalidraw's `next` channel
  (docs/frontend.md, FD3). After an update, run `pnpm check`, `pnpm test` and
  `pnpm build` (the build fails if the font CDN address moved), then go through
  the "check at every Excalidraw update" items in docs/frontend.md section 10
  in a browser.
- **No request to another server.** Fonts, icons and scripts come from our own
  image. `deploy/nginx.conf` enforces this with a Content Security Policy; do not
  loosen it without asking. The board's address is its key: never put it in a link
  to another site.
- **Must work on plain HTTP** (`http://server:8080`), where browsers have no
  `crypto.randomUUID`, `crypto.subtle` or `navigator.clipboard`.
- **Packages**: only those in docs/frontend.md FN-11. Ask before adding one.
  Versions are exact. The pnpm version is in `package.json` and `Dockerfile`; change
  both together.
- **Style**: Biome formats (2 spaces, single quotes, 100 columns). Named exports.
  One component per file, named like the file. Imports across folders use `@/`.
  No `any`, no `!`. Few comments, the same as in C#.
- **Texts** are short, plain and professional English. The product is
  called **Inkbar** (`ui/appName.ts`).

## Skills (`.claude/skills/`)

Task playbooks in the open Agent Skills format, one folder per skill:
`.claude/skills/<skill>/SKILL.md`. Claude Code, opencode, Copilot and Cursor
discover that folder by themselves. **Any other assistant (for example
Codex): before starting a task that matches a row below, open and follow
`.claude/skills/<skill>/SKILL.md`.** Keep a single copy of each skill; no
copies or symlinks in other tool folders.

| Skill | Use when |
|---|---|
| `dev-machine` | before any build, test run, container, image build or dev server: keep an eye on free RAM (stop only below 512 MB), one heavy task at a time |
| `aot-check` | after any C# / package change: find active IL2xxx/IL3xxx warnings and AOT pitfalls |
| `style-check` | before finishing: naming (IDE1006), 80/120 line length, blank lines, usings, layering, UTC |
| `add-endpoint` | new or changed HTTP endpoint / request / response |
| `add-tests` | new or changed tests, and every bug fix or behaviour change |
| `add-repository-method` | new or changed query, SQL text, repository method or row DTO |
| `add-db-migration` | any schema change: table, column, index, constraint |
| `add-db-provider` | support for another database (PostgreSQL, SQL Server, ...) |

## Commits

- Commit only when the user explicitly asks (see "Scope").
- A commit message is a short subject line, a blank line and a plain
  description of what changed and why.
- On Windows PowerShell 5.1, write the message to a file and use
  `git commit -F <file>`. An inline message with double quotes in it is split
  into separate arguments, and git reads the pieces as paths.
- No `Co-Authored-By`, `Signed-off-by`, "Generated with" or any other
  signature or attribution line.

## Before you finish

1. `dotnet build backend/Inkbar/Inkbar.csproj` succeeds with no new
   warnings, and **no new IL2xxx/IL3xxx warnings**.
   `dotnet test backend/Inkbar.slnx` passes, and changed behaviour has a
   test.
2. New serialized types (HTTP and hub) are in `AppJsonContext`. New
   repository/row classes have `[DapperAot]`.
3. New SQL exists for **every** database in `Infra/Repositories/<Db>/`, and
   migrations exist in every `Infra/Migrations/<Db>/` folder.
4. No new `using` lines outside `Global.cs` (except `using static <Area>ApiHandler;`).
5. Prefer 80 columns. A statement that fits within 120 stays on one line; past
   120 it is broken (one argument per line, long strings split with `+`).
   Chains of 2+ calls are one call per line. Blank lines separate statements
   and continuation lines have none.
6. Names follow the table above. Members that use no instance state are
   `static`, unless they implement an interface member.
7. Layering holds: Core has no Infra/Api/SignalR/driver references, and Api
   calls Core services only.
8. Time comes from `TimeProvider` and is UTC. Element and presence payloads
   stay opaque.
9. Frontend changes: `pnpm check`, `pnpm test` and `pnpm build` pass in
   `frontend/`.
10. `docs/requirements-status.md` reflects what is now done.
