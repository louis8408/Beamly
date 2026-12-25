using Beamly.Domain.Ports;

namespace Beamly.Infrastructure.Streaming;

/// <summary>
/// Counts what the sound capture did between reports: sound Windows delivered, silence Beamly added, and how often
/// silence had to be added while sound was playing (heard as a tick). Not thread-safe; times from any fixed start.
/// </summary>
internal sealed class AudioStatistics(int bytesPerSecond)
{
    /// <summary>Longer waits mean nothing was playing, not that Windows was late.</summary>
    private static readonly TimeSpan QuietPc = TimeSpan.FromSeconds(1);

    private TimeSpan _lastReport;
    private TimeSpan? _lastCapture;
    private bool _padding;
    private TimeSpan _paddingStarted;
    private long _capturedBytes;
    private long _paddedBytes;
    private int _gaps;
    private TimeSpan _longestWait;

    public void Captured(int bytes, TimeSpan now)
    {
        if (_lastCapture is { } last && now - last < QuietPc && now - last > _longestWait)
        {
            _longestWait = now - last;
        }

        // silence that sound came back from within a moment was a hole in the sound, not a quiet PC
        if (_padding && now - _paddingStarted < QuietPc)
        {
            _gaps++;
        }

        _lastCapture = now;
        _capturedBytes += bytes;
        _padding = false;
    }

    public void Padded(int bytes, TimeSpan now)
    {
        if (!_padding)
        {
            _paddingStarted = now;
        }

        _padding = true;
        _paddedBytes += bytes;
    }

    public SoundReport Report(TimeSpan now)
    {
        var report = new SoundReport((now - _lastReport).TotalSeconds, Milliseconds(_capturedBytes), Milliseconds(_paddedBytes), _gaps, _longestWait.TotalMilliseconds);
        _lastReport = now;
        _capturedBytes = 0;
        _paddedBytes = 0;
        _gaps = 0;
        _longestWait = TimeSpan.Zero;
        return report;
    }

    private long Milliseconds(long bytes) => bytes * 1000 / bytesPerSecond;
}
