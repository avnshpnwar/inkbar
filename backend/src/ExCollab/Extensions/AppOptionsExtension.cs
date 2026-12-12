namespace ExCollab.Extensions;

public static class AppOptionsExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddAppOptions(IConfiguration config)
        {
            services.Configure<CorsOptions>(config.GetSection(CorsOptions.NAME));

            services.Configure<CollabOptions>(config.GetSection(CollabOptions.NAME));

            services.Configure<ResidencyOptions>(config.GetSection(ResidencyOptions.NAME));

            services.Configure<PersistenceOptions>(config.GetSection(PersistenceOptions.NAME));

            services.Configure<MaintenanceOptions>(config.GetSection(MaintenanceOptions.NAME));

            services.Configure<FilesOptions>(config.GetSection(FilesOptions.NAME));

            services.Configure<DatabaseOptions>(config.GetSection(DatabaseOptions.NAME));

            return services;
        }
    }
}
