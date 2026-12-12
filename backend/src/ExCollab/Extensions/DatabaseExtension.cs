namespace ExCollab.Extensions;

public static class DatabaseExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddDatabase(IConfiguration config)
        {
            var databaseOptions = GetDatabaseOptions(config);

            var connectionString = databaseOptions.ConnectionString;

            switch (databaseOptions.Provider)
            {
                case DatabaseProvider.Sqlite:
                    services.AddSingleton<DbDataSource>(_ =>
                        SqliteFactory.Instance.CreateDataSource(WithForeignKeys(connectionString)));
                    services.AddSingleton<IBoardSql, SqliteBoardSql>();
                    services.AddSingleton<IBoardFileSql, SqliteBoardFileSql>();
                    services.AddSingleton<IBoardSnapshotSql, SqliteBoardSnapshotSql>();
                    services.AddSingleton<IBoardSearchDialect, SqliteBoardSearchDialect>();
                    services.AddSingleton<IMigrationDialect, SqliteMigrationDialect>();
                    services.AddSingleton<IDbErrorClassifier, SqliteDbErrorClassifier>();
                    break;
                case DatabaseProvider.MySql:
                    services.AddSingleton<DbDataSource>(_ => new MySqlDataSource(connectionString));
                    services.AddSingleton<IBoardSql, MySqlBoardSql>();
                    services.AddSingleton<IBoardFileSql, MySqlBoardFileSql>();
                    services.AddSingleton<IBoardSnapshotSql, MySqlBoardSnapshotSql>();
                    services.AddSingleton<IBoardSearchDialect, MySqlBoardSearchDialect>();
                    services.AddSingleton<IMigrationDialect, MySqlMigrationDialect>();
                    services.AddSingleton<IDbErrorClassifier, MySqlDbErrorClassifier>();
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported database provider '{databaseOptions.Provider}'.");
            }

            // stateless: the board registry (a singleton) depends on it
            services.AddSingleton<IBoardRepository, BoardRepository>();

            services.AddSingleton<IBoardFileRepository, BoardFileRepository>();

            services.AddSingleton<IBoardSnapshotRepository, BoardSnapshotRepository>();

            services.AddSingleton<DatabaseMigrator>();

            services
                .AddHealthChecks()
                .AddCheck<DatabaseHealthCheck>("database", tags: [HEALTH_READY_TAG]);

            return services;
        }
    }

    extension(WebApplication app)
    {
        public async Task MigrateDatabaseAsync()
        {
            var migrator = app.Services.GetRequiredService<DatabaseMigrator>();

            await migrator.MigrateAsync();
        }
    }

    private static DatabaseOptions GetDatabaseOptions(IConfiguration config)
    {
        var databaseOptions = config
            .GetSection(DatabaseOptions.NAME)
            .Get<DatabaseOptions>() ?? new DatabaseOptions();

        if (string.IsNullOrWhiteSpace(databaseOptions.ConnectionString))
        {
            throw new InvalidOperationException(
                "Database connection string is missing. Set Database:ConnectionString.");
        }

        return databaseOptions;
    }

    // SQLite enforces foreign keys (and so ON DELETE CASCADE) only when asked to
    private static string WithForeignKeys(string connectionString)
    {
        SqliteConnectionStringBuilder builder = new(connectionString)
        {
            ForeignKeys = true
        };

        return builder.ToString();
    }
}
