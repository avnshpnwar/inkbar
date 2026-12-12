namespace ExCollab.Tests.Extensions;

public sealed class DatabaseExtensionTests
{
    [Theory]
    [InlineData(null, typeof(MySqlBoardSql), typeof(MySqlMigrationDialect), typeof(MySqlBoardSearchDialect))]
    [InlineData("MySql", typeof(MySqlBoardSql), typeof(MySqlMigrationDialect), typeof(MySqlBoardSearchDialect))]
    [InlineData("mariadb", typeof(MySqlBoardSql), typeof(MySqlMigrationDialect), typeof(MySqlBoardSearchDialect))]
    [InlineData("SQLITE", typeof(SqliteBoardSql), typeof(SqliteMigrationDialect), typeof(SqliteBoardSearchDialect))]
    public void ProviderSelectsMatchingImplementations(
        string? provider,
        Type boardSql,
        Type migrationDialect,
        Type searchDialect)
    {
        using var services = new ServiceCollection()
            .AddSingleton(TimeProvider.System)
            .AddDatabase(CreateConfiguration(provider, "Data Source=unused"))
            .BuildServiceProvider();

        Assert.IsType(boardSql, services.GetRequiredService<IBoardSql>());

        Assert.IsType(migrationDialect, services.GetRequiredService<IMigrationDialect>());

        Assert.IsType(searchDialect, services.GetRequiredService<IBoardSearchDialect>());
    }

    [Fact]
    public void SqliteAlwaysEnforcesForeignKeys()
    {
        using var services = new ServiceCollection()
            .AddDatabase(CreateConfiguration("Sqlite", "Data Source=unused.db"))
            .BuildServiceProvider();

        var dataSource = services.GetRequiredService<DbDataSource>();

        Assert.True(new SqliteConnectionStringBuilder(dataSource.ConnectionString).ForeignKeys);
    }

    [Fact]
    public void MissingConnectionStringFailsAtStartup()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddDatabase(CreateConfiguration("Sqlite", " ")));

        Assert.Contains("Database:ConnectionString", exception.Message);
    }

    [Fact]
    public void UnknownProviderFailsAtStartup()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddDatabase(CreateConfiguration("Postgres", "Data Source=unused")));
    }

    private static IConfiguration CreateConfiguration(string? provider, string connectionString)
    {
        Dictionary<string, string?> settings = new()
        {
            ["Database:ConnectionString"] = connectionString
        };

        if (provider != null)
        {
            settings["Database:Provider"] = provider;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
    }
}
