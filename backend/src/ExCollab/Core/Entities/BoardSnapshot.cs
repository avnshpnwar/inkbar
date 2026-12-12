namespace ExCollab.Core.Entities;

public class BoardSnapshot
{
    public Guid Id { get; set; }

    public Guid BoardId { get; set; }

    public DateTimeOffset TakenAt { get; set; }

    public int ElementCount { get; set; }

    // gzip of a JSON array of the board's elements, without deleted ones
    public required byte[] Data { get; set; }
}
