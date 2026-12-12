---
name: add-endpoint
description: Add or change an HTTP endpoint in ExCollab using the project's AOT-safe minimal-API pattern (Api/Controllers *Group + *ApiHandler, Api/Schema DTOs, AppJsonContext registration, Core service call). Use when the user asks for a new API, route, endpoint, request/response field or controller.
---

# Add a minimal-API endpoint

Read `CLAUDE.md` first, and the HTTP API table in `docs/architecture.md`
section 7.1. An endpoint that is not in that table needs the user's approval
and a doc update. Endpoints are AOT minimal APIs. There are no MVC
controllers, even though the folder is called `Controllers`.

## Steps

1. **Business logic goes in Core first.** Add or extend a method on a Core
   service (`backend/src/ExCollab/Core/Services/`). If it needs data, add a
   port method to `Core/Plugins/I*Repository.cs` and implement it in the
   shared repository with SQL for every database. The Api layer never touches
   repositories.

2. **DTOs** (only if the body differs from an existing type):
   - `Api/Schema/Request/<Action><Thing>Request.cs`
   - `Api/Schema/Response/<Thing>Response.cs` with a static factory
     `internal static Task<XxxResponse> FromXxxAsync(Entity entity)`
   - Every property gets `[JsonPropertyName("camelCase")]` and a non-null
     default (`= string.Empty;`, `= [];`, `= new();`) or `required`.
   - Request properties use `{ get; set; }`, not `init`: with `init` the JSON
     source generator drops the defaults and missing fields become `null`.
   - Timestamps are `DateTimeOffset` in UTC.

3. **Register every new serialized type** in
   `backend/src/ExCollab/AppJsonContext.cs`:
   `[JsonSerializable(typeof(XxxRequest))]`. A missing entry compiles fine
   but fails at runtime in the native binary.

4. **Route group.** Extend the existing `<Area>Group.cs`, or create
   `Api/Controllers/<Area>Group.cs`:

```csharp
namespace ExCollab.Api.Controllers;

using static BoardApiHandler;

public static class BoardGroup
{
    extension(IEndpointRouteBuilder app)
    {
        public RouteGroupBuilder MapBoardApis()
        {
            var boardApi = app.MapGroup("/boards").WithTags("Board");

            boardApi
                .MapPost("", (
                    [FromBody] CreateBoardRequest createBoardRequest,
                    BoardService boardService,
                    CancellationToken cancellationToken) =>
                    CreateBoardAsync(createBoardRequest, boardService, cancellationToken))
                .Produces<CreateBoardResponse>(StatusCodes.Status201Created)
                .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
                .WithName("CreateBoard")
                .WithSummary("Create board")
                .WithDescription("Create a board with a name and a search flag.");

            return boardApi;
        }
    }
}

internal static class BoardApiHandler
{
    internal static async Task<IResult> CreateBoardAsync(
        CreateBoardRequest createBoardRequest,
        BoardService boardService,
        CancellationToken cancellationToken)
    {
        var board = await boardService.CreateBoardAsync(
            createBoardRequest.Name,
            createBoardRequest.IsSearchable,
            cancellationToken);

        var result = await CreateBoardResponse.FromBoardAsync(board);

        return TypedResults.Created($"/api/boards/{board.Id}", result);
    }
}
```

   - Take `CancellationToken cancellationToken` last (bound to
     `RequestAborted`) and pass it to the Core service, which passes it to the
     repository.
   - The lambda only forwards to the handler. The handler validates
     (`Ensure...` helpers that throw `ProblemException`), calls the Core
     service, maps to the response and returns `TypedResults`.
   - Board ids are route parameters with the `:guid` constraint.
   - Validation errors: `Dictionary<string, List<string>>` with JSON-path keys,
     thrown as
     `new ProblemException(HttpStatusCode.BadRequest, "Validation failed", errors)`.
   - There is no authentication: never add `RequireAuthorization()`.

5. **Wire up** in `backend/src/ExCollab/Program.cs`: register a new service
   (`builder.Services.AddScoped<BoardService>();`, followed by a blank line)
   and map the group on the `/api` group next to the others
   (`api.MapBoardApis();`).

6. **Global usings.** A new namespace (e.g. a new folder) gets a
   `global using` in `Global.cs`. Do not add `using` lines to the file.

7. **nginx.** Everything under `/api/` is already proxied. A route outside
   `/api` needs a `location` in `deploy/nginx.conf`, and the user's approval.

8. **Tests**: cover success, validation errors and 404 in
   `backend/src/ExCollab.Tests/Api/` with `ApiFactory` (see the `add-tests`
   skill).

9. **Verify**: run `dotnet test backend/src/ExCollab.slnx`, then the
   `aot-check` skill (no active IL warnings; RDG must be able to generate the
   endpoint) and the `style-check` skill.
