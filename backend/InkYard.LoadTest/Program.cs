LoadTestOptions options;

try
{
    options = LoadTestOptions.Parse(args);
}
catch (Exception ex) when (ex is ArgumentException or UriFormatException)
{
    Console.Error.WriteLine(ex.Message);

    Console.Error.WriteLine(LoadTestOptions.USAGE);

    return 2;
}

using CancellationTokenSource stop = new();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;

    stop.Cancel();
};

using LoadTestRun loadTestRun = new(options);

try
{
    return await loadTestRun.RunAsync(stop.Token) ? 0 : 1;
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    Console.WriteLine("Stopped");

    return 1;
}
