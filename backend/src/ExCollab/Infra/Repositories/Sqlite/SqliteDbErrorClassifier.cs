namespace ExCollab.Infra.Repositories.Sqlite;

public sealed class SqliteDbErrorClassifier : IDbErrorClassifier
{
    private const int SQLITE_BUSY = 5;

    private const int SQLITE_LOCKED = 6;

    private const int SQLITE_CONSTRAINT_PRIMARYKEY = 1555;

    private const int SQLITE_CONSTRAINT_UNIQUE = 2067;

    // another connection holds the write lock on the file
    public bool IsRetryable(DbException exception)
    {
        return exception is SqliteException { SqliteErrorCode: SQLITE_BUSY or SQLITE_LOCKED };
    }

    // the extended code: a foreign key failure shares the basic SQLITE_CONSTRAINT code
    public bool IsDuplicateKey(DbException exception)
    {
        return exception is SqliteException
        {
            SqliteExtendedErrorCode: SQLITE_CONSTRAINT_PRIMARYKEY or SQLITE_CONSTRAINT_UNIQUE
        };
    }
}
