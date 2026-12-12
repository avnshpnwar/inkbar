namespace ExCollab.Extensions;

public static class ReverseProxyExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddReverseProxySupport()
        {
            // nginx runs in the same container, and loopback is a known proxy by default
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            });

            return services;
        }
    }
}
