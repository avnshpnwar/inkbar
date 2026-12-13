namespace InkYard.Tests.Fakes;

// listens only to the meters it created, so tests running at the same time do
// not count each other's measurements
public sealed class RecordingMeterFactory : IMeterFactory
{
    private readonly List<Meter> meters = [];

    private readonly MeterListener listener = new();

    private readonly ConcurrentDictionary<string, double> values = new();

    private readonly ConcurrentDictionary<string, int> counts = new();

    public RecordingMeterFactory()
    {
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (meters.Contains(instrument.Meter))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };

        listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) => Record(instrument, value, tags));

        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));

        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));

        listener.Start();
    }

    public Meter Create(MeterOptions options)
    {
        Meter meter = new(options);

        meters.Add(meter);

        return meter;
    }

    // a gauge's current value, or the sum of a counter, optionally for one tag value
    public double Read(string name, string? tagValue = null)
    {
        listener.RecordObservableInstruments();

        return values.GetValueOrDefault(Key(name, tagValue));
    }

    // how many measurements a counter or histogram got
    public int Count(string name, string? tagValue = null) => counts.GetValueOrDefault(Key(name, tagValue));

    public void Dispose()
    {
        listener.Dispose();

        foreach (var meter in meters)
        {
            meter.Dispose();
        }
    }

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        List<string> keys = [Key(instrument.Name, null)];

        foreach (var tag in tags)
        {
            keys.Add(Key(instrument.Name, tag.Value?.ToString()));
        }

        foreach (var key in keys)
        {
            if (instrument.IsObservable)
            {
                values[key] = value;
            }
            else
            {
                values.AddOrUpdate(key, value, (_, sum) => sum + value);
            }

            counts.AddOrUpdate(key, 1, (_, count) => count + 1);
        }
    }

    private static string Key(string name, string? tagValue) => tagValue == null ? name : $"{name}:{tagValue}";
}
