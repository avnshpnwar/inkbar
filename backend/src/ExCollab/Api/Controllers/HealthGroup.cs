namespace ExCollab.Api.Controllers;

public static class HealthGroup
{
    extension(IEndpointRouteBuilder app)
    {
        public IEndpointRouteBuilder MapHealthApis()
        {
            // live: the process answers; no checks run
            app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

            // ready: every check tagged HEALTH_READY_TAG passes (database reachable, ...)
            app.MapHealthChecks("/health/ready", new HealthCheckOptions
            {
                Predicate = check => check.Tags.Contains(HEALTH_READY_TAG)
            });

            return app;
        }
    }
}
