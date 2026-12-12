namespace ExCollab.Infra.Maintenance;

public sealed class BroadcastWorker(
    ILogger<BroadcastWorker> logger,
    BoardBroadcastService boardBroadcastService,
    IOptions<CollabOptions> collabOptions,
    TimeProvider timeProvider) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return Task.WhenAll(
            RunElementTicksAsync(stoppingToken),
            RunPresenceTicksAsync(stoppingToken));
    }

    private async Task RunElementTicksAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(collabOptions.Value.ElementTickMs), timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                boardBroadcastService.BroadcastElements();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Element tick failed");
            }
        }
    }

    private async Task RunPresenceTicksAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(collabOptions.Value.PresenceTickMs), timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                boardBroadcastService.BroadcastPresence();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Presence tick failed");
            }
        }
    }
}
