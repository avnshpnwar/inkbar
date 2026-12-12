namespace ExCollab.Api.Controllers;

using static VersionApiHandler;

public record AppVersion
{
    [JsonPropertyName("version")]
    public required string Version { get; init; }

    [JsonPropertyName("commit")]
    public required string Commit { get; init; }
}

public static class VersionGroup
{
    extension(IEndpointRouteBuilder app)
    {
        public RouteGroupBuilder MapVersionApis()
        {
            var versionApi = app.MapGroup("/version").WithTags("Version");

            versionApi
                .MapGet("", () => GetVersion())
                .Produces<AppVersion>(StatusCodes.Status200OK)
                .WithName("GetVersion")
                .WithSummary("Get app version")
                .WithDescription("Return the backend build version and git commit.");

            return versionApi;
        }
    }
}

internal static class VersionApiHandler
{
    internal static IResult GetVersion()
    {
        AppVersion appVersion = new()
        {
            Version = Environment.GetEnvironmentVariable("APP_VERSION") ?? "N/A",
            Commit = Environment.GetEnvironmentVariable("GIT_COMMIT") ?? "N/A"
        };

        return TypedResults.Ok(appVersion);
    }
}
