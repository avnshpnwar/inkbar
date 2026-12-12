namespace ExCollab.Infra.Utils;

// degraded, not unhealthy: the app still serves boards already in memory
public sealed class BoardMemoryHealthCheck(
    BoardRegistry boardRegistry,
    BoardPersistenceService boardPersistenceService,
    IOptions<ResidencyOptions> residencyOptions) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (boardPersistenceService.HasFailingSaves)
            return Task.FromResult(HealthCheckResult.Degraded("Saving board changes is failing."));

        if (boardRegistry.GetResidentBytes() > residencyOptions.Value.MaxResidentBytes)
            return Task.FromResult(HealthCheckResult.Degraded("Boards in memory are over the memory budget."));

        return Task.FromResult(HealthCheckResult.Healthy());
    }
}
