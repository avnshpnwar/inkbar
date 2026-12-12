namespace ExCollab.Extensions;

public static class MaintenanceExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddMaintenance()
        {
            services.AddSingleton<SnapshotService>();

            services.AddSingleton<MaintenanceService>();

            services.AddHostedService<NightlyMaintenanceWorker>();

            return services;
        }
    }
}
