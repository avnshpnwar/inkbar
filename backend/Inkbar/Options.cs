namespace Inkbar;

public class CorsOptions
{
    public const string NAME = "CorsOptions";

    // empty by default: the shipped image serves frontend and API from one origin
    public string[] AllowedUrls { get; set; } = [];
}

public class CollabOptions
{
    public const string NAME = "Collab";

    public int ElementTickMs { get; set; } = 100;

    public int PresenceTickMs { get; set; } = 50;

    public int MaxMembersPerBoard { get; set; } = 50;

    public int MaxReceiveMessageBytes { get; set; } = 1024 * 1024;

    public int MaxElementBytes { get; set; } = 512 * 1024;

    // tombstones included
    public int MaxElementsPerBoard { get; set; } = 20_000;

    public long MaxBoardBytes { get; set; } = 50L * 1024 * 1024;

    public int MaxPresenceBytes { get; set; } = 2 * 1024;
}

public class ResidencyOptions
{
    public const string NAME = "Residency";

    public long MaxResidentBytes { get; set; } = 1536L * 1024 * 1024;

    public int EvictAfterSeconds { get; set; } = 60;

    public int MaxConcurrentLoads { get; set; } = 8;
}

public class PersistenceOptions
{
    public const string NAME = "Persistence";

    public int AutosaveSeconds { get; set; } = 10;

    public int MaxConcurrentFlushes { get; set; } = 4;
}

public class MaintenanceOptions
{
    public const string NAME = "Maintenance";

    // time of day, UTC
    public TimeOnly RunAtUtc { get; set; } = new(3, 0);

    public int SnapshotsToKeep { get; set; } = 3;

    // grace period for open tabs that were offline: they still hold erased
    // elements and send them again after reconnecting, and only the kept
    // erased element (with its higher version) stops them
    public int TombstoneRetentionDays { get; set; } = 7;

    public int OrphanFileGraceHours { get; set; } = 24;

    // 0 keeps unused boards forever
    public int BoardRetentionDays { get; set; } = 730;

    // how long a board that someone deleted can be brought back in the database
    public int DeletedBoardRetentionDays { get; set; } = 30;

    public int DeleteBatchSize { get; set; } = 1000;
}

public class FilesOptions
{
    public const string NAME = "Files";

    public int MaxFileBytes { get; set; } = 5 * 1024 * 1024;

    public long MaxBoardFileBytes { get; set; } = 200L * 1024 * 1024;

    // comma-separated: the binder appends to a default array instead of
    // replacing it, so a list could never drop a default type
    public string AllowedMimeTypes { get; set; } = "image/png,image/jpeg,image/gif,image/webp,image/svg+xml";
}

public class DatabaseOptions
{
    public const string NAME = "Database";

    public DatabaseProvider Provider { get; set; } = DatabaseProvider.MySql;

    public string ConnectionString { get; set; } = string.Empty;
}
