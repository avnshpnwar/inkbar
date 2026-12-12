namespace ExCollab;

public class CorsOptions
{
    public const string NAME = "CorsOptions";

    // empty by default: the shipped image serves frontend and API from one origin
    public string[] AllowedUrls { get; set; } = [];
}

public class DatabaseOptions
{
    public const string NAME = "Database";

    public DatabaseProvider Provider { get; set; } = DatabaseProvider.MySql;

    public string ConnectionString { get; set; } = string.Empty;
}
