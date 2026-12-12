namespace ExCollab.Api.ExceptionHandlers;

public class GenericExceptionHandler(
    ILogger<GenericExceptionHandler> logger,
    IProblemDetailsService problemDetailsService,
    TimeProvider timeProvider) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problemStatusCode = HttpStatusCode.InternalServerError;

        var problemMessage = "Internal Server Error.";

        if (exception is not ProblemException)
        {
            logger.LogError(exception, "Unhandled Exception: {UnhandledExceptionMessage}", exception.Message);
        }
        else
        {
            problemMessage = exception.Message;

            if (exception.Data[PROBLEM_CODE] is HttpStatusCode statusCode)
            {
                problemStatusCode = statusCode;
            }
        }

        var status = (int)problemStatusCode;

        // force this header so we can write using ProblemDetailService
        httpContext.Request.Headers.Accept = "application/problem+json";

        httpContext.Response.StatusCode = status;

        var problemDetailsContext = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Type = $"https://httpstatuses.io/{status}",
                Title = ReasonPhrases.GetReasonPhrase(status),
                Status = status,
                Detail = problemMessage,
            }
        };

        problemDetailsContext.ProblemDetails.Extensions.TryAdd("requestId", httpContext.TraceIdentifier);

        problemDetailsContext.ProblemDetails.Extensions.TryAdd("timeStamp", timeProvider.GetUtcNow().ToString("o"));

        if (exception.Data[PROBLEM_BAD_REQUEST] is Dictionary<string, List<string>> validationErrors)
        {
            problemDetailsContext.ProblemDetails.Extensions.TryAdd("errors", validationErrors);
        }

        return await problemDetailsService.TryWriteAsync(problemDetailsContext);
    }
}
