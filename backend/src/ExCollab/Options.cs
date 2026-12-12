namespace ExCollab;

public class CorsOptions
{
    public const string NAME = "CorsOptions";

    // empty by default: the shipped image serves frontend and API from one origin
    public string[] AllowedUrls { get; set; } = [];
}

public class CollabOptions
{
    public const string NAME = "Collab";

    public int MaxElementBytes { get; set; } = 512 * 1024;

    // tombstones included
    public int MaxElementsPerBoard { get; set; } = 20_000;

    public long MaxBoardBytes { get; set; } = 50L * 1024 * 1024;
}

public class DatabaseOptions
{
    public const string NAME = "Database";

    public DatabaseProvider Provider { get; set; } = DatabaseProvider.MySql;

    public string ConnectionString { get; set; } = string.Empty;
}
