namespace ExCollab.Infra.Repositories;

public interface IBoardSearchDialect
{
    // words arrive already split and stripped of full-text operator characters;
    // each one matches the start of a word, so results appear while typing
    Task<string> BuildQueryAsync(
        DbConnection connection,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken);

    Task SyncNameAsync(
        DbConnection connection,
        DbTransaction transaction,
        string boardId,
        string name);

    Task RemoveNameAsync(
        DbConnection connection,
        DbTransaction transaction,
        string boardId);
}
