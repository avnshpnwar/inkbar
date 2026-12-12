namespace ExCollab.Core.Entities;

public class BoardFile
{
    public Guid BoardId { get; set; }

    public required string FileId { get; set; }

    public required string MimeType { get; set; }

    public required byte[] Data { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
