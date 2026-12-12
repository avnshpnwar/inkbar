namespace ExCollab.Extensions;

public static class AllowedSitesExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddAllowedSites(IConfiguration configuration)
        {
            var corsOptions = configuration
                .GetSection(CorsOptions.NAME)
                .Get<CorsOptions>() ?? new CorsOptions();

            services.AddCors(options =>
            {
                options.AddPolicy(CORS_POLICY, policy =>
                {
                    policy
                        .WithOrigins(corsOptions.AllowedUrls)
                        .AllowAnyHeader()
                        .AllowAnyMethod();
                });
            });

            return services;
        }
    }
}
