namespace ExCollab.LoadTest;

public sealed class LoadTestRun(LoadTestOptions options) : IDisposable
{
    private const int SEED_BATCH = 50;

    private const int MOVES_PER_SECOND = 20;

    private static readonly TimeSpan reportInterval = TimeSpan.FromSeconds(10);

    private readonly LoadTestStats stats = new();

    private readonly HttpClient httpClient = new() { BaseAddress = options.Url };

    // true when the server met the targets
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        var people = options.Boards * options.Members;

        Console.WriteLine($"{options.Boards} boards x {options.Members} people = {people} connections, " +
            $"{options.ActiveMembers} active on each board");

        // 1. Boards with a drawing on them
        List<Guid> boardIds = [];

        for (var i = 0; i < options.Boards; i++)
        {
            boardIds.Add(await CreateBoardAsync(i, cancellationToken));
        }

        // 2. People join a few at a time, spread over the boards
        using var botsStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        List<Task> bots = [];

        try
        {
            for (var i = 0; i < people; i++)
            {
                var member = i / options.Boards;

                Bot bot = new(
                    options,
                    stats,
                    httpClient,
                    boardIds[i % options.Boards],
                    $"bot{member}",
                    member < options.ActiveMembers);

                bots.Add(bot.RunAsync(botsStop.Token));

                await Task.Delay(TimeSpan.FromSeconds(1.0 / options.RampPerSecond), cancellationToken);
            }

            // 3. Measure once everyone is on their board
            await WaitForEveryoneAsync(people, cancellationToken);

            stats.StartRecording();

            var elapsed = await MeasureAsync(cancellationToken);

            return Report(elapsed);
        }
        finally
        {
            await botsStop.CancelAsync();

            await Task.WhenAll(bots);
        }
    }

    public void Dispose() => httpClient.Dispose();

    private async Task<Guid> CreateBoardAsync(int number, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "/api/boards",
            new { name = $"Load test {number}", isSearchable = false },
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var board = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

        var boardId = board.GetProperty("id").GetGuid();

        using HubSocket hubSocket = new();

        await hubSocket.ConnectAsync(options.Url, boardId, cancellationToken);

        await hubSocket.InvokeAsync("Join", """{"name":"seed"}""", cancellationToken);

        foreach (var batch in Enumerable.Range(0, options.Elements).Chunk(SEED_BATCH))
        {
            var elements = string.Join(',', batch.Select(i => Bot.NewElement($"seed-{i}", 1, 0)));

            await hubSocket.InvokeAsync("PushElements", $"[{elements}]", cancellationToken);
        }

        return boardId;
    }

    private async Task WaitForEveryoneAsync(int people, CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();

        while (stats.Connected < people)
        {
            // watchers leave and come back, so nearly everyone is enough later on
            if (Stopwatch.GetElapsedTime(startedAt) > TimeSpan.FromSeconds(30))
            {
                if (stats.Connected >= people * 0.99)
                    return;

                throw new InvalidOperationException(
                    $"Only {stats.Connected} of {people} people could join. {stats.FirstFailure}");
            }

            await Task.Delay(100, cancellationToken);
        }
    }

    private async Task<TimeSpan> MeasureAsync(CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();

        var lastFrames = 0L;

        while (Stopwatch.GetElapsedTime(startedAt).TotalSeconds < options.Seconds)
        {
            var remaining = TimeSpan.FromSeconds(options.Seconds) - Stopwatch.GetElapsedTime(startedAt);

            var wait = remaining < reportInterval ? remaining : reportInterval;

            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }

            var frames = stats.Frames;

            var seconds = Stopwatch.GetElapsedTime(startedAt).TotalSeconds;

            Console.WriteLine($"{seconds,5:F0} s: {stats.Connected} connected, " +
                $"{(frames - lastFrames) / Math.Max(1, wait.TotalSeconds):F0} frames/s, " +
                $"p95 {stats.EditLatency.GetPercentile(95)} ms, {stats.Disconnects} disconnects");

            lastFrames = frames;
        }

        return Stopwatch.GetElapsedTime(startedAt);
    }

    private bool Report(TimeSpan elapsed)
    {
        var plannedSends = options.Boards * options.ActiveMembers * MOVES_PER_SECOND * elapsed.TotalSeconds;

        var sentPercent = plannedSends == 0 ? 100 : stats.Sends / plannedSends * 100;

        Console.WriteLine();

        Console.WriteLine($"Edit latency:   {stats.EditLatency}");

        Console.WriteLine($"Join and load:  {stats.JoinLatency}");

        Console.WriteLine($"Received:       {stats.Frames / elapsed.TotalSeconds:F0} frames/s, " +
            $"{stats.Bytes / elapsed.TotalSeconds / 1024 / 1024:F1} MB/s");

        Console.WriteLine($"Disconnects:    {stats.Disconnects}");

        Console.WriteLine($"Missed frames:  {stats.MissedFrames}");

        Console.WriteLine($"Server errors:  {stats.ServerErrors}");

        Console.WriteLine($"Moves sent:     {sentPercent:F0}% of the plan");

        if (stats.FirstFailure != null)
        {
            Console.WriteLine($"First failure:  {stats.FirstFailure}");
        }

        // a test machine that cannot keep up says nothing about the server
        if (sentPercent < 95)
        {
            Console.WriteLine("INVALID: this machine is too slow to create the load");

            return false;
        }

        var isMeasured = options.ActiveMembers == 0 || stats.EditLatency.Count > 0;

        var passed = isMeasured
            && stats.EditLatency.GetPercentile(95) <= options.MaxP95Ms
            && stats is { Disconnects: 0, MissedFrames: 0, ServerErrors: 0 };

        Console.WriteLine(passed ? "PASSED" : "FAILED");

        return passed;
    }
}
