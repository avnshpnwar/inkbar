namespace ExCollab.Infra.Repositories.Sqlite;

public sealed class SqliteDbErrorClassifier : IDbErrorClassifier
{
    private const int SQLITE_BUSY = 5;

    private const int SQLITE_LOCKED = 6;

    // another connection holds the write lock on the file
    public bool IsRetryable(DbException exception)
    {
        return exception is SqliteException { SqliteErrorCode: SQLITE_BUSY or SQLITE_LOCKED };
    }
}
