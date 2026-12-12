namespace ExCollab.Extensions;

public static class RealtimeExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddRealtime()
        {
            services
                .AddSignalR()
                .AddJsonProtocol(options =>
                {
                    options.PayloadSerializerOptions.TypeInfoResolver = AppJsonContext.Default;
                });

            services
                .AddOptions<HubOptions>()
                .Configure<IOptions<CollabOptions>>((hubOptions, collabOptions) =>
                {
                    hubOptions.MaximumReceiveMessageSize = collabOptions.Value.MaxReceiveMessageBytes;
                });

            services.AddSingleton<IBoardBroadcaster, BoardBroadcaster>();

            services.AddSingleton<BoardBroadcastService>();

            services.AddSingleton<CollabService>();

            services.AddHostedService<BroadcastWorker>();

            return services;
        }
    }

    extension(WebApplication app)
    {
        public void MapBoardHub()
        {
            app.UseWhen(
                context => context.Request.Path.StartsWithSegments("/hubs"),
                branch => branch.UseMiddleware<BoardConnectionMiddleware>());

            app.MapHub<BoardHub>("/hubs/board");
        }
    }
}
