namespace ExCollab.Tests.Extensions;

public sealed class AppOptionsExtensionTests
{
    [Theory]
    [InlineData(null, 3, 0)]
    [InlineData("21:30", 21, 30)]
    [InlineData("00:00", 0, 0)]
    public void MaintenanceTimeIsConfigurable(string? runAtUtc, int hour, int minute)
    {
        var options = GetMaintenanceOptions(runAtUtc);

        Assert.Equal(new TimeOnly(hour, minute), options.RunAtUtc);
    }

    [Fact]
    public void InvalidMaintenanceTimeIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => GetMaintenanceOptions("25:00"));
    }

    private static MaintenanceOptions GetMaintenanceOptions(string? runAtUtc)
    {
        Dictionary<string, string?> settings = [];

        if (runAtUtc != null)
        {
            settings["Maintenance:RunAtUtc"] = runAtUtc;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        using var services = new ServiceCollection()
            .AddAppOptions(configuration)
            .BuildServiceProvider();

        return services.GetRequiredService<IOptions<MaintenanceOptions>>().Value;
    }
}
