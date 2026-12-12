namespace ExCollab.Api.Controllers;

using static SnapshotApiHandler;

public static class SnapshotGroup
{
    extension(IEndpointRouteBuilder app)
    {
        public RouteGroupBuilder MapSnapshotApis()
        {
            var snapshotApi = app.MapGroup("/boards/{boardId:guid}/snapshots").WithTags("Snapshot");

            snapshotApi
                .MapGet("", (
                    Guid boardId,
                    SnapshotService snapshotService,
                    CancellationToken cancellationToken) =>
                    GetSnapshotsAsync(boardId, snapshotService, cancellationToken))
                .Produces<List<SnapshotResponse>>(StatusCodes.Status200OK)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .WithName("GetSnapshots")
                .WithSummary("List snapshots")
                .WithDescription("Return the board's nightly snapshots, newest first.");

            snapshotApi
                .MapPost("/{snapshotId:guid}/restore", (
                    Guid boardId,
                    Guid snapshotId,
                    SnapshotService snapshotService,
                    CancellationToken cancellationToken) =>
                    RestoreSnapshotAsync(boardId, snapshotId, snapshotService, cancellationToken))
                .Produces<CreateBoardResponse>(StatusCodes.Status201Created)
                .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
                .WithName("RestoreSnapshot")
                .WithSummary("Restore snapshot into a new board")
                .WithDescription("Create a new board with the snapshot's elements and files. The original " +
                    "board does not change. Returns the new board id.");

            return snapshotApi;
        }
    }
}

internal static class SnapshotApiHandler
{
    internal static async Task<IResult> GetSnapshotsAsync(
        Guid boardId,
        SnapshotService snapshotService,
        CancellationToken cancellationToken)
    {
        var snapshots = await snapshotService.GetSnapshotsAsync(boardId, cancellationToken);

        List<SnapshotResponse> result = [.. snapshots.Select(SnapshotResponse.FromSummary)];

        return TypedResults.Ok(result);
    }

    internal static async Task<IResult> RestoreSnapshotAsync(
        Guid boardId,
        Guid snapshotId,
        SnapshotService snapshotService,
        CancellationToken cancellationToken)
    {
        var board = await snapshotService.RestoreSnapshotAsync(boardId, snapshotId, cancellationToken);

        var result = await CreateBoardResponse.FromBoardAsync(board);

        return TypedResults.Created($"/api/boards/{board.Id}", result);
    }
}
