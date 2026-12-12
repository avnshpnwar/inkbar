namespace ExCollab.Core.Entities;

public class Board
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public bool IsSearchable { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset LastActivityAt { get; set; }
}
