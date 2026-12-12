namespace ExCollab.Infra.Repositories;

[DapperAot]
internal sealed class BoardRow
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public bool IsSearchable { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime LastActivityAt { get; set; }

    public Board ToBoard() => new()
    {
        Id = Id,
        Name = Name,
        IsSearchable = IsSearchable,
        CreatedAt = AsUtc(CreatedAt),
        UpdatedAt = AsUtc(UpdatedAt),
        LastActivityAt = AsUtc(LastActivityAt)
    };

    // the database stores UTC without a kind; drivers return Unspecified
    private static DateTimeOffset AsUtc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}

[DapperAot]
internal sealed class BoardElementRow
{
    public string ElementId { get; set; } = "";

    public int Version { get; set; }

    public long VersionNonce { get; set; }

    public bool IsDeleted { get; set; }

    public string? FileId { get; set; }

    public byte[] Data { get; set; } = [];

    public ElementEntry ToElementEntry() => new(
        ElementId,
        Version,
        VersionNonce,
        IsDeleted,
        FileId,
        Data);
}
