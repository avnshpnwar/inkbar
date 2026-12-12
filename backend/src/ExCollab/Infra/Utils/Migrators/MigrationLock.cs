namespace ExCollab.Infra.Utils.Migrators;

public sealed class MigrationLock(
    DbConnection? connection = null,
    Func<Task>? releaseAsync = null) : IAsyncDisposable
{
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (releaseAsync != null)
                await releaseAsync();
        }
        finally
        {
            if (connection != null)
                await connection.DisposeAsync();
        }
    }
}
