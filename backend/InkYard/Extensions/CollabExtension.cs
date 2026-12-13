namespace InkYard.Extensions;

public static class CollabExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddCollab()
        {
            services.AddSingleton<BoardRegistry>();

            services.AddSingleton<BoardMetrics>();

            services.AddSingleton<BoardPersistenceService>();

            services.AddHostedService<PersistenceWorker>();

            services
                .AddHealthChecks()
                .AddCheck<BoardMemoryHealthCheck>("boards", tags: [HEALTH_READY_TAG]);

            return services;
        }
    }
}
