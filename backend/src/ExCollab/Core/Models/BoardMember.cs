namespace ExCollab.Core.Models;

// UserId is assigned by the server, one per connection
public sealed record BoardMember(
    string UserId,
    string ConnectionId,
    string Name);
