namespace ExCollab.Infra.Repositories;

[DapperAot]
internal sealed class BoardFileRow
{
    public Guid BoardId { get; set; }

    public string FileId { get; set; } = "";

    public string MimeType { get; set; } = "";

    public byte[] Data { get; set; } = [];

    public DateTime CreatedAt { get; set; }

    // the database stores UTC without a kind; drivers return Unspecified
    public BoardFile ToBoardFile() => new()
    {
        BoardId = BoardId,
        FileId = FileId,
        MimeType = MimeType,
        Data = Data,
        CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(CreatedAt, DateTimeKind.Utc))
    };
}
