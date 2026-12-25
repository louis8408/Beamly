using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

/// <summary>What the sound capture reports to the log, so ticks in the sound can be traced to their cause.</summary>
public sealed class AudioStatisticsTests
{
    private const int BytesPerSecond = 48_000 * 4;
    private static readonly TimeSpan Ms = TimeSpan.FromMilliseconds(1);

    private static int Bytes(int milliseconds) => BytesPerSecond / 1000 * milliseconds;

    [Fact]
    public void Reports_captured_sound_and_the_longest_gap_between_deliveries()
    {
        var stats = new AudioStatistics(BytesPerSecond);
        stats.Captured(Bytes(20), 0 * Ms);
        stats.Captured(Bytes(20), 20 * Ms);
        stats.Captured(Bytes(20), 75 * Ms);

        var line = stats.Report(10_000 * Ms).Describe();

        Assert.Contains("captured 60 ms of sound", line, StringComparison.Ordinal);
        Assert.Contains("added 0 ms of silence", line, StringComparison.Ordinal);
        Assert.Contains("longest wait for Windows 55 ms", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Counts_silence_added_while_sound_was_playing_as_a_gap_you_can_hear()
    {
        var stats = new AudioStatistics(BytesPerSecond);
        stats.Captured(Bytes(20), 0 * Ms);
        stats.Padded(Bytes(20), 100 * Ms);   // sound was playing a moment ago: an audible gap
        stats.Padded(Bytes(20), 120 * Ms);   // same gap continues
        stats.Captured(Bytes(20), 140 * Ms);
        stats.Padded(Bytes(20), 5_000 * Ms); // long after the sound stopped: just a quiet PC

        var line = stats.Report(10_000 * Ms).Describe();

        Assert.Contains("added 60 ms of silence", line, StringComparison.Ordinal);
        Assert.Contains("1 gaps while sound was playing", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Starts_each_report_afresh()
    {
        var stats = new AudioStatistics(BytesPerSecond);
        stats.Captured(Bytes(20), 0 * Ms);
        stats.Padded(Bytes(20), 100 * Ms);
        stats.Report(10_000 * Ms);

        var line = stats.Report(20_000 * Ms).Describe();

        Assert.Contains("captured 0 ms of sound", line, StringComparison.Ordinal);
        Assert.Contains("added 0 ms of silence", line, StringComparison.Ordinal);
        Assert.Contains("0 gaps while sound was playing", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Does_not_count_the_sound_stopping_as_a_gap()
    {
        var stats = new AudioStatistics(BytesPerSecond);
        stats.Captured(Bytes(20), 0 * Ms);
        stats.Padded(Bytes(20), 100 * Ms); // the video was paused: silence follows the sound...
        stats.Padded(Bytes(20), 120 * Ms);

        var line = stats.Report(10_000 * Ms).Describe(); // ...and the sound never came back within a moment

        Assert.Contains("0 gaps while sound was playing", line, StringComparison.Ordinal);
    }
}
