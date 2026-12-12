namespace ExCollab.Tests.Api;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly string ALLOWED_ORIGIN = "http://frontend.test";

    public SqliteTestDatabase Database { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // never Development: user-secrets would override the settings below and
        // the tests would migrate and write to the developer's real database
        builder.UseEnvironment("Testing");

        builder.UseSetting("Database:Provider", "Sqlite");

        builder.UseSetting("Database:ConnectionString", Database.ConnectionString);

        builder.UseSetting("CorsOptions:AllowedUrls:0", ALLOWED_ORIGIN);

        builder.UseSetting("Logging:LogLevel:Default", "None");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            Database.Dispose();
        }
    }
}
