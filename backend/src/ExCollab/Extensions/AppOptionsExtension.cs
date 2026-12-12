namespace ExCollab.Extensions;

public static class AppOptionsExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddAppOptions(IConfiguration config)
        {
            services.Configure<CorsOptions>(config.GetSection(CorsOptions.NAME));

            return services;
        }
    }
}
