namespace ExCollab.Infra.Repositories;

public interface IDbErrorClassifier
{
    bool IsRetryable(DbException exception);

    bool IsDuplicateKey(DbException exception);
}
