using Beamly.Domain.Ports;

namespace Beamly.Application.Diagnostics;

public enum MetricGroup
{
    WiFi,
    Sound,
}

public readonly record struct MetricPoint(DateTime At, double Value);

/// <summary>One number from the cast reports over time, e.g. the share of packets dropped.</summary>
public sealed class MetricSeries
{
    private readonly Queue<MetricPoint> _points = new();
    private readonly Func<double, bool> _worthALook;
    private MetricPoint[]? _snapshot;

    internal MetricSeries(MetricGroup group, string name, string unit, double minimumAxisTop, Func<double, bool> worthALook)
    {
        MinimumAxisTop = minimumAxisTop;
        Group = group;
        Name = name;
        Unit = unit;
        _worthALook = worthALook;
    }

    public MetricGroup Group { get; }

    public string Name { get; }

    public string Unit { get; }

    /// <summary>The chart's y axis reaches at least this high, so normal wobble (10 vs 11 ms) looks flat.</summary>
    public double MinimumAxisTop { get; }

    public IReadOnlyList<MetricPoint> Points => _snapshot ??= [.. _points];

    /// <summary>Whether a value should stand out in the chart (dropped packets, sound gaps...).</summary>
    public bool IsWorthALook(double value) => _worthALook(value);

    internal void Add(MetricPoint point, int maxPoints)
    {
        _points.Enqueue(point);
        while (_points.Count > maxPoints)
        {
            _points.Dequeue();
        }

        _snapshot = null;
    }

    internal void Clear()
    {
        _points.Clear();
        _snapshot = null;
    }
}

/// <summary>
/// The history of every number in the cast reports, grouped into Wi-Fi and Sound, for the diagnostics charts.
/// Not thread-safe: feed it from one thread (the UI thread).
/// </summary>
public sealed class DiagnosticsHistory
{
    /// <summary>Six hours of 10-second reports.</summary>
    public const int MaxPoints = 6 * 360;

    private readonly MetricSeries _sent = new(MetricGroup.WiFi, "Sent", "Mbps", 1, _ => false);
    private readonly MetricSeries _dropped = new(MetricGroup.WiFi, "Dropped late", "%", 1, v => v >= 0.5);
    private readonly MetricSeries _errors = new(MetricGroup.WiFi, "Send errors", "", 1, v => v > 0);
    private readonly MetricSeries _wifiWait = new(MetricGroup.WiFi, "Longest wait", "ms", 300, v => v >= 200);
    private readonly MetricSeries _captured = new(MetricGroup.Sound, "Sound captured", "ms", 10_000, _ => false);
    private readonly MetricSeries _silence = new(MetricGroup.Sound, "Silence added", "ms", 1000, _ => false);
    private readonly MetricSeries _gaps = new(MetricGroup.Sound, "Gaps while playing", "", 1, v => v > 0);
    private readonly MetricSeries _soundWait = new(MetricGroup.Sound, "Longest wait for Windows", "ms", 100, v => v >= 60);

    public DiagnosticsHistory()
    {
        Series = [_sent, _dropped, _errors, _wifiWait, _captured, _silence, _gaps, _soundWait];
    }

    public IReadOnlyList<MetricSeries> Series { get; }

    public MetricSeries Find(string name) => Series.Single(s => s.Name == name);

    public void Add(StreamReport report, DateTime at)
    {
        switch (report)
        {
            case WifiSendReport wifi:
                Add(_sent, at, wifi.Mbps);
                Add(_dropped, at, wifi.DropPercent);
                Add(_errors, at, wifi.SendErrors);
                Add(_wifiWait, at, wifi.LongestWaitMs);
                break;
            case SoundReport sound:
                Add(_captured, at, sound.CapturedMs);
                Add(_silence, at, sound.SilenceMs);
                Add(_gaps, at, sound.Gaps);
                Add(_soundWait, at, sound.LongestWaitMs);
                break;
        }
    }

    public void Clear()
    {
        foreach (var series in Series)
        {
            series.Clear();
        }
    }

    private static void Add(MetricSeries series, DateTime at, double value) => series.Add(new MetricPoint(at, value), MaxPoints);
}
