namespace ExCollab.Infra.Maintenance;

public sealed class PersistenceWorker(
    ILogger<PersistenceWorker> logger,
    BoardPersistenceService boardPersistenceService,
    TimeProvider timeProvider) : BackgroundService
{
    private static readonly TimeSpan checkInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(checkInterval, timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await boardPersistenceService.RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Autosave run failed");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutdown: StopAsync runs the final flush
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        // no token: the flush must finish even when the host's stop timeout runs out
        var unsavedCount = await boardPersistenceService.FlushAllAsync(CancellationToken.None);

        if (unsavedCount > 0)
        {
            logger.LogError("Shutdown flush failed: {BoardCount} boards still have unsaved changes", unsavedCount);

            return;
        }

        logger.LogInformation("Shutdown flush completed");
    }
}
