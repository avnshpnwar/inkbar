namespace ExCollab.Core.Utils;

public class TimeIt(string operationName, ILogger logger) : IDisposable
{
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();

    public void Dispose()
    {
        stopwatch.Stop();

        logger.LogInformation(
            "{Operation} took {ElapsedMilliseconds} ms",
            operationName,
            stopwatch.Elapsed.TotalMilliseconds);

        GC.SuppressFinalize(this);
    }
}
