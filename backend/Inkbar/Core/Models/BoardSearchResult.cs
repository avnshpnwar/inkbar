namespace Inkbar.Core.Models;

public sealed record BoardSearchResult(
    IReadOnlyList<Board> Boards,
    int Page,
    int PageSize);
