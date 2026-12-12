namespace ExCollab.Infra.Repositories.MySql;

public sealed class MySqlDbErrorClassifier : IDbErrorClassifier
{
    // concurrent upserts on the same board can deadlock or wait too long
    public bool IsRetryable(DbException exception)
    {
        return exception is MySqlException
        {
            ErrorCode: MySqlErrorCode.LockDeadlock or MySqlErrorCode.LockWaitTimeout
        };
    }

    public bool IsDuplicateKey(DbException exception)
    {
        return exception is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry };
    }
}
