namespace ExCollab.Infra.Maintenance;

public sealed class NightlyMaintenanceWorker(
    ILogger<NightlyMaintenanceWorker> logger,
    MaintenanceService maintenanceService,
    IOptions<MaintenanceOptions> maintenanceOptions,
    TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            var nextRunAt = MaintenanceService.GetNextRun(
                timeProvider.GetUtcNow(),
                maintenanceOptions.Value.RunAtUtc);

            logger.LogInformation("Next maintenance run at {NextRunAt:u}", nextRunAt);

            await WaitUntilAsync(nextRunAt, stoppingToken);

            try
            {
                await maintenanceService.RunAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Maintenance run failed");
            }
        }
    }

    // a timer may fire a little early, which would start the same run twice
    private async Task WaitUntilAsync(DateTimeOffset runAt, CancellationToken stoppingToken)
    {
        while (timeProvider.GetUtcNow() < runAt)
        {
            var remaining = runAt - timeProvider.GetUtcNow();

            await Task.Delay(
                remaining > TimeSpan.FromMilliseconds(1) ? remaining : TimeSpan.FromMilliseconds(1),
                timeProvider,
                stoppingToken);
        }
    }
}
