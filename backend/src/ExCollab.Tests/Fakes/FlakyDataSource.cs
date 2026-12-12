namespace ExCollab.Tests.Fakes;

public sealed class FlakyDataSource(
    DbDataSource inner,
    DbException exception,
    int failures) : DbDataSource
{
    public int Attempts { get; private set; }

    public override string ConnectionString => inner.ConnectionString;

    protected override DbConnection CreateDbConnection() => inner.CreateConnection();

    protected override async ValueTask<DbConnection> OpenDbConnectionAsync(CancellationToken cancellationToken)
    {
        Attempts++;

        if (Attempts <= failures)
            throw exception;

        return await inner.OpenConnectionAsync(cancellationToken);
    }
}
