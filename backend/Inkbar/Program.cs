var builder = WebApplication.CreateSlimBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
}

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddAppLogging(builder);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolver = AppJsonContext.Default;
});

builder.Services.AddAppOptions(builder.Configuration);

builder.Services.AddAllowedSites(builder.Configuration);

builder.Services.AddReverseProxySupport();

builder.Services.AddOpenApi();

builder.Services.AddHealthChecks();

builder.Services.AddDatabase(builder.Configuration);

builder.Services.AddCollab();

builder.Services.AddRealtime();

builder.Services.AddMaintenance();

builder.Services.AddScoped<BoardService>();

builder.Services.AddScoped<BoardFileService>();

// time for the shutdown flush; the container grace period is 30 s
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(25));

builder.Services.AddProblemDetails();

builder.Services.AddExceptionHandler<GenericExceptionHandler>();

var app = builder.Build();

await app.MigrateDatabaseAsync();

app.UseForwardedHeaders();

// probes call /health every few seconds; logging them would drown the real requests
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/health"),
    branch => branch.UseMiddleware<RequestSummaryMiddleware>());

app.UseExceptionHandler();

app.UseCors(CORS_POLICY);

app.Map("/", () => Results.Redirect("/api/swagger", permanent: false));

app.MapHealthApis();

var api = app.MapGroup("/api");

api.MapOpenApi();

api.MapVersionApis();

api.MapBoardApis();

api.MapBoardFileApis();

api.MapSnapshotApis();

app.MapBoardHub();

app.UseSwaggerUI(options =>
{
    options.RoutePrefix = "api/swagger";
    options.SwaggerEndpoint("/api/openapi/v1.json", "v1");
    options.DefaultModelsExpandDepth(-1);
});

app.Run();
