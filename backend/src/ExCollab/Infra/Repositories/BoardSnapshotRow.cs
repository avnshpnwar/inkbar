namespace ExCollab.Infra.Repositories;

[DapperAot]
internal sealed class BoardSnapshotRow
{
    public Guid Id { get; set; }

    public Guid BoardId { get; set; }

    public DateTime TakenAt { get; set; }

    public int ElementCount { get; set; }

    public byte[] Data { get; set; } = [];

    // the database stores UTC without a kind; drivers return Unspecified
    public BoardSnapshot ToBoardSnapshot() => new()
    {
        Id = Id,
        BoardId = BoardId,
        TakenAt = new DateTimeOffset(DateTime.SpecifyKind(TakenAt, DateTimeKind.Utc)),
        ElementCount = ElementCount,
        Data = Data
    };
}

[DapperAot]
internal sealed class SnapshotSummaryRow
{
    public Guid Id { get; set; }

    public DateTime TakenAt { get; set; }

    public int ElementCount { get; set; }

    public SnapshotSummary ToSnapshotSummary() => new(
        Id,
        new DateTimeOffset(DateTime.SpecifyKind(TakenAt, DateTimeKind.Utc)),
        ElementCount);
}
