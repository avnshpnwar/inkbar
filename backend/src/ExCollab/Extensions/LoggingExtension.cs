namespace ExCollab.Extensions;

public static class LoggingExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddAppLogging(WebApplicationBuilder builder)
        {
            builder.Logging.ClearProviders();

            if (builder.Environment.IsDevelopment())
            {
                services.AddSingleton<ConsoleFormatter, DozzlePlainFormatter>();

                builder.Logging.AddConsole(options =>
                {
                    options.FormatterName = DOZZLE_PLAIN;
                });
            }
            else
            {
                services.AddSingleton<ConsoleFormatter, DozzleJsonFormatter>();

                builder.Logging.AddConsole(options =>
                {
                    options.FormatterName = DOZZLE_JSON;
                });
            }

            return services;
        }
    }

    internal static string ToDozzleLevel(LogLevel logLevel) => logLevel switch
    {
        LogLevel.Trace => "Trace",
        LogLevel.Debug => "Debug",
        LogLevel.Information => "Info",
        LogLevel.Warning => "Warn",
        LogLevel.Error => "Error",
        LogLevel.Critical => "Fatal",
        _ => "Info"
    };
}

public sealed class DozzleJsonFormatter(TimeProvider timeProvider) : ConsoleFormatter(DOZZLE_JSON)
{
    public override void Write<TState>(
        in LogEntry<TState> logEntry,
        IExternalScopeProvider? scopeProvider,
        TextWriter textWriter)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();

            writer.WriteString("level", LoggingExtension.ToDozzleLevel(logEntry.LogLevel));

            writer.WriteString("timestamp", timeProvider.GetUtcNow().ToString("yyyy-MM-ddTHH:mm:ss.fffZ"));

            writer.WriteString("category", logEntry.Category);

            writer.WriteString("type", logEntry.Category.Split('.')[^1]);

            writer.WriteString("traceId", Activity.Current?.TraceId.ToString() ?? string.Empty);

            writer.WriteString("message", logEntry.Formatter(logEntry.State, logEntry.Exception));

            if (logEntry.Exception != null)
            {
                writer.WriteString("exception", logEntry.Exception.ToString());
            }

            writer.WriteEndObject();
        }

        textWriter.WriteLine(Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length));
    }
}

public sealed class DozzlePlainFormatter(TimeProvider timeProvider) : ConsoleFormatter(DOZZLE_PLAIN)
{
    public override void Write<TState>(
        in LogEntry<TState> logEntry,
        IExternalScopeProvider? scopeProvider,
        TextWriter textWriter)
    {
        var level = LoggingExtension.ToDozzleLevel(logEntry.LogLevel);

        var timestamp = timeProvider.GetUtcNow().ToString("HH:mm:ss");

        var message = logEntry.Formatter(logEntry.State, logEntry.Exception);

        var logLine = $"{timestamp}Z [{level}] [{logEntry.Category}] {message}";

        if (logEntry.Exception != null)
        {
            logLine += $" Exception: {logEntry.Exception}";
        }

        textWriter.WriteLine(logLine);
    }
}
