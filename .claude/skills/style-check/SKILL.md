---
name: style-check
description: Check C# changes in ExCollab against the project's hand-written conventions (naming, 80/120 line length, blank-line rhythm, Global.cs usings, onion layering, UTC time, opaque payloads). Use before finishing any C# change, when reviewing a diff or PR, or when the user asks to check style, lint, conventions, formatting or naming.
---

# Style check

The conventions are defined in `AGENTS.md` at the repository root. This skill
verifies them on the **changed** files. Do not reformat untouched code.

## 1. Which files changed

```bash
git diff --name-only HEAD -- '*.cs'
git ls-files --others --exclude-standard -- '*.cs'
```

## 2. .editorconfig rules (naming, blank lines, code style)

`backend/src/.editorconfig` defines the rules. Report them with the SDK's
built-in formatter in verify mode. It changes no files:

```bash
dotnet format style backend/src/ExCollab.slnx --verify-no-changes --severity info

# members that should be static; "format style" does not report these
dotnet format analyzers backend/src/ExCollab.slnx --verify-no-changes --severity info --diagnostics CA1822
```

Report only diagnostics in changed files. Key rules:

- IDE1006 naming: `Async` suffix on async methods and local functions,
  PascalCase local functions, camelCase private fields without `_`,
  UPPER_SNAKE constants and public `static readonly` fields, `I` prefix on
  interfaces
- IDE2000: no multiple blank lines
- IDE0040: explicit accessibility modifiers

## 3. Manual review (not covered by .editorconfig)

- **Line length**: prefer 80. A statement that fits within 120 stays on one
  line. Past 120 it is broken: calls get one argument per line, long strings
  are split with `+` so the first line ends near 80. A chain of 2+ calls
  (including LINQ) is one call per line, even when short. Multi-parameter
  declarations take one parameter per line. Raw SQL is exempt. See the
  examples in AGENTS.md.
- **Blank line between statements**: every statement is separated by one
  blank line, except tight groups of related declarations. Continuation lines
  of one statement have no blank line between them. No blank line right after
  `{` or right before `}`.
- **Usings**: no `using` lines in files. Imports go in `Global.cs` as
  `global using`. The only exception is `using static <Area>ApiHandler;`.
- **Layering**: `Core/**` must not reference Infra types, SignalR, Dapper, DB
  drivers, `HttpClient` or Api types. Api handlers and the hub call Core
  services, never repositories.
- **Time**: no `DateTime.Now`, `DateTime.UtcNow` or `DateTimeOffset.UtcNow`.
  Time comes from the injected `TimeProvider`. No `NOW()` /
  `UTC_TIMESTAMP()` in query conditions; cutoffs are parameters.
- **Opaque payloads**: no new model of Excalidraw element fields beyond `id`,
  `version`, `versionNonce`, `isDeleted`, `fileId`. Element bytes are never
  re-serialized. Payloads and element data are never logged.
- **Board lock**: no `await`, DB call or broadcast inside a `lock` block.
- **Endpoints**: the route lambda forwards to an `internal static` handler in
  `<Area>ApiHandler`. Each endpoint has `.Produces`, `.WithName`,
  `.WithSummary` and `.WithDescription`.
- **Errors**: `ProblemException` with `HttpStatusCode` over HTTP; the `Error`
  event in the hub. No hand-written error responses.
- **Logging**: structured templates with PascalCase placeholders, no string
  interpolation in log calls. `TimeIt` around DB/external calls.
- **DI**: primary constructors, parameters used directly (not copied to
  fields).
- **Static (CA1822)**: a method or property that uses no instance state
  (no fields, primary-constructor parameters or `this`) must be `static`.
  Leave a member as an instance member when it implements an interface member
  (e.g. `FolderName` in `IMigrationDialect`, the `I<Thing>Sql` properties).
  Making it static breaks the build (CS0736). `.editorconfig` silences CA1822
  in `Infra/Repositories/` and `Infra/Utils/Migrators/`, so review private
  helpers in those folders by eye. Report any other CA1822 hint as must fix.
- **File placement**: `Options.cs` holds only options classes. Enums and helper
  types get their own file.
- **Databases (open/closed)**: SQL text lives only in `<Db><Thing>Sql`
  classes, never in a shared repository. A new SQL property or migration
  exists for **every** database folder. The provider `switch` exists only in
  `Extensions/DatabaseExtension.cs`; no other class checks
  `DatabaseProvider` or the driver type. Ids are passed as text,
  timestamps as `.UtcDateTime`, blobs as `(object)bytes`.
- **Comments**: sparse, no XML docs, no commented-out code.
- AOT rules: run the `aot-check` skill if serialization, SignalR, Dapper,
  endpoints or packages changed.

## Report

List findings per file as `path:line rule - fix`. Group them into *must fix*
(over 120 columns, usings, IDE1006, layering, AOT, time, opaque payloads) and
*should fix* (a statement broken although it fits in 120, a chain not split
per call, blank lines). Fix them only if the user asked for fixes. Otherwise
report only.
