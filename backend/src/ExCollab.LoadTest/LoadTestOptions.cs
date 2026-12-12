namespace ExCollab.LoadTest;

public sealed class LoadTestOptions
{
    public const string USAGE = """
        Usage: ExCollab.LoadTest --url http://localhost:8080 [options]

          --boards 5          boards to create
          --members 20        people on each board
          --active 25         percent of them who move and draw; the rest watch
          --elements 300      shapes on each board at the start
          --seconds 60        how long to measure, after everyone has joined
          --ramp 50           people who join per second
          --max-p95 250       fail when the p95 edit latency is higher (ms)

        The boards stay in the database, so use a throwaway one.
        """;

    public Uri Url { get; private set; } = new("http://localhost:8080");

    public int Boards { get; private set; } = 5;

    public int Members { get; private set; } = 20;

    public int ActivePercent { get; private set; } = 25;

    public int Elements { get; private set; } = 300;

    public int Seconds { get; private set; } = 60;

    public int RampPerSecond { get; private set; } = 50;

    public int MaxP95Ms { get; private set; } = 250;

    // at least one person per board draws, unless nobody should
    public int ActiveMembers => ActivePercent == 0 ? 0 : Math.Max(1, Members * ActivePercent / 100);

    public static LoadTestOptions Parse(string[] args)
    {
        LoadTestOptions options = new();

        if (args.Length % 2 != 0)
            throw new ArgumentException("Every option needs a value.");

        foreach (var pair in args.Chunk(2))
        {
            switch (pair[0])
            {
                case "--url":
                    options.Url = new Uri(pair[1]);
                    break;
                case "--boards":
                    options.Boards = ParseNumber(pair, 1);
                    break;
                case "--members":
                    options.Members = ParseNumber(pair, 1);
                    break;
                case "--active":
                    options.ActivePercent = Math.Min(100, ParseNumber(pair, 0));
                    break;
                case "--elements":
                    options.Elements = ParseNumber(pair, 0);
                    break;
                case "--seconds":
                    options.Seconds = ParseNumber(pair, 1);
                    break;
                case "--ramp":
                    options.RampPerSecond = ParseNumber(pair, 1);
                    break;
                case "--max-p95":
                    options.MaxP95Ms = ParseNumber(pair, 1);
                    break;
                default:
                    throw new ArgumentException($"Unknown option {pair[0]}.");
            }
        }

        return options;
    }

    private static int ParseNumber(string[] pair, int minimum)
    {
        if (int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= minimum)
            return number;

        throw new ArgumentException($"{pair[0]} must be a number of at least {minimum}.");
    }
}
