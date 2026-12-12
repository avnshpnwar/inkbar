---
name: aot-check
description: Verify that ExCollab code is Native AOT and trimming safe. Use after adding or changing C# code, NuGet packages, JSON types, SignalR hub methods, Dapper queries, configuration binding or minimal-API endpoints, or when the user mentions AOT, trimming, IL2026, IL3050, IL2xxx/IL3xxx warnings, reflection, "PublishAot" or "native publish".
---

# AOT / trimming check

The app ships with `<PublishAot>true</PublishAot>`. The trim and AOT analyzers
therefore run on every `dotnet build`. Some IL2026/IL3050 warnings are
expected and **suppressed in source** by the source generators (the Request
Delegate Generator for `MapGet/MapPost/...`, and the configuration binding
generator for `Configure<T>` / `.Get<T>()`). Only **active** IL warnings need
action.

## 1. Build

From the repository root:

```bash
dotnet build backend/src/ExCollab/ExCollab.csproj --no-incremental
```

- Suppressed warnings do not appear in the build output. Any `IL2xxx` /
  `IL3xxx` warning you see is active.
- No IL warnings: clean.
- Any `IL2xxx` / `IL3xxx` warning: fix each one using the table below. Do not
  silence it with `#pragma`, `[UnconditionalSuppressMessage]` or `NoWarn`
  unless the user explicitly approves.
- `CS9270` (InterceptsLocation deprecated) comes from the Dapper.AOT
  generator. It is known noise, not an AOT problem.

## 2. Static review of the diff

Check the changed files (`git diff`) for these patterns even if the build is
clean, because some only fail at runtime in a native binary:

| Pattern | Fix |
|---|---|
| `JsonSerializer.Serialize(x)` / `Deserialize<T>(s)` without type info | `JsonSerializer.Serialize(x, AppJsonContext.Default.T)` and add `[JsonSerializable(typeof(T))]` to `backend/src/ExCollab/AppJsonContext.cs` |
| `init` property with a default on a deserialized type | `{ get; set; }`; the source generator drops `init` defaults, so missing fields become `null` |
| New request/response/payload type not in `AppJsonContext` | add `[JsonSerializable(typeof(T))]`; also add `List<T>` / `Dictionary<,>` shapes if they are serialized at the top level |
| `TypedResults.Ok(x)` / `.Produces<T>()` with a new `T` | `T` must be in `AppJsonContext` (`ConfigureHttpJsonOptions` uses it as the only resolver) |
| New hub method argument or return type, or a new `SendAsync` payload | `T` must be in `AppJsonContext` (the hub protocol uses it through `JsonHubProtocolOptions`) |
| `Hub<T>` (strongly typed hub) | plain `Hub` plus `SendAsync(AppConstant.<METHOD>, ...)`; `Hub<T>` fails at runtime under Native AOT |
| Hub method parameter `IAsyncEnumerable<T>` / `ChannelReader<T>` with a value-type `T` | not supported under AOT; use a reference type or a normal method |
| MessagePack hub protocol | not supported under AOT; JSON only |
| Dapper call in a class without `[DapperAot]`, or a row type without `[DapperAot]` | add `[DapperAot]`; map to an `internal sealed class XxxRow` |
| Dapper `Query<dynamic>`, tuples, or mapping straight to a domain entity | use a `XxxRow` DTO with `ToXxx()` |
| Dapper `CommandDefinition` | DAP057: falls back to reflection; pass the token to `OpenConnectionAsync` / transactions instead |
| Dapper parameter of type `byte[]` | Dapper.AOT 1.1.0 expands it like a list (`PackListParameters`), so SQLite fails with "row value misused" and MySQL with a syntax error; pass `data = (object)bytes` |
| `Activator.CreateInstance`, `Type.GetType(string)`, `MakeGenericType`, `GetMethod(...).Invoke`, `dynamic`, `Expression.Compile()` | replace with explicit code or generics |
| `Enum.GetValues(typeof(T))`, `Enum.Parse(Type, ...)` | `Enum.GetValues<T>()`, `Enum.Parse<T>(...)` |
| MVC controllers, `AddControllers()`, `[ApiController]` | minimal API `*Group` / `*ApiHandler` (see the `add-endpoint` skill) |
| Options class with constructor parameters or private setters | public get/set (or `required`) properties only |
| Culture-sensitive APIs (`ToUpper()`, `string.Compare` without comparison) | `InvariantGlobalization` is on: use `ToUpperInvariant()`, `StringComparison.Ordinal*` |
| `union` type passed to `JsonSerializer`, `TypedResults` or `SendAsync` | map it to a plain DTO in the Api layer; unions stay internal |
| New NuGet package in the app | confirm it declares `IsAotCompatible`/`IsTrimmable` or is documented as AOT safe; otherwise stop and tell the user |

To see what a source generator produced (Dapper.AOT interceptors, the
Request Delegate Generator, the JSON context), emit the generated files into
a scratch folder and read them:

```bash
dotnet build backend/src/ExCollab/ExCollab.csproj --no-incremental \
    -p:EmitCompilerGeneratedFiles=true \
    -p:CompilerGeneratedFilesOutputPath=<scratch>/gen
```

Dapper.AOT writes `Dapper.AOT.Analyzers/.../ExCollab.generated.cs`, with one
`CommandFactoryN` per parameter shape.

## 3. Real native publish

The Docker build runs the real Native AOT publish (Alpine,
`linux-musl-x64`). It takes minutes, so **run it only when the user asks**.
When a change touches packages, native libraries (SQLite, DB drivers),
Dapper queries, SignalR or the Dockerfile, say that an image build is due
instead of running it. The app refuses to start without a database, so give
it SQLite:

```bash
docker build -t excollab:aot-check .
docker run --rm -d -p 8080:8080 --name excollab-aot-check \
    -e Database__Provider=Sqlite \
    -e "Database__ConnectionString=Data Source=/tmp/excollab.db" \
    excollab:aot-check
curl -fsS http://localhost:8080/health/ready
docker logs excollab-aot-check
docker stop excollab-aot-check
```

`/health/ready` checks the database, and the log shows the migrations. For
MySQL, start the dev database (`docker compose -f dev-compose.yml up -d
mysql`) and run the image on the compose network with
`Database__Provider=MySql` and
`Database__ConnectionString=Server=mysql;Database=excollab;User ID=excollab;Password=excollab`.

Until an endpoint calls a repository method, the native binary only runs
the migrator and the health check. The tests run under JIT, so a Dapper
call is proven under AOT only once an API or hub test path reaches it in
the image.

CI builds the same image on every pull request and fails if the image passes
`IMAGE_SIZE_LIMIT_MB` (`.github/workflows/ci.yml`).

## Report

Summarize: IL warnings (file:line, rule, fix applied or proposed) and any
static-review findings. If you ran the image, report its size and whether
`/health/ready` answered.
