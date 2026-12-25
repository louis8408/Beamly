using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

/// <summary>
/// Windows' loopback capture delivers nothing while the PC is silent; the pump fills the gap so
/// ffmpeg's audio input never stalls (which would also stall the video).
/// </summary>
public sealed class SilencePaddingTests
{
    private const int BytesPerSecond = 48_000 * 2 * 2; // 48 kHz, 16-bit, stereo
    private static readonly TimeSpan Slack = TimeSpan.FromMilliseconds(60);

    [Fact]
    public void Pads_up_to_the_clock_minus_slack_when_nothing_was_captured()
    {
        var bytes = SilencePadding.BytesNeeded(TimeSpan.FromSeconds(1), 0, BytesPerSecond, blockAlign: 4, Slack, sinceLastCapture: null);

        Assert.Equal(BytesPerSecond - (BytesPerSecond * 60 / 1000), bytes);
    }

    [Fact]
    public void Pads_nothing_while_real_audio_keeps_up()
    {
        Assert.Equal(0, SilencePadding.BytesNeeded(TimeSpan.FromSeconds(1), BytesPerSecond, BytesPerSecond, 4, Slack, null));
    }

    [Fact]
    public void Always_pads_whole_sample_frames()
    {
        var bytes = SilencePadding.BytesNeeded(TimeSpan.FromMilliseconds(333), 7, BytesPerSecond, 4, Slack, null);

        Assert.Equal(0, bytes % 4);
    }

    /// <summary>
    /// Windows delivers sound in small bursts a few ms apart. Padding whenever the clock was a little ahead put slivers
    /// of silence in the middle of the sound: 1-3 audible ticks every 10 s on the Elfin Flip.
    /// </summary>
    [Fact]
    public void Pads_nothing_while_windows_is_still_delivering_even_when_a_little_behind()
    {
        var behind = BytesPerSecond * 9 / 10; // 100 ms behind the clock, 40 ms past the slack

        Assert.Equal(0, SilencePadding.BytesNeeded(TimeSpan.FromSeconds(1), behind, BytesPerSecond, 4, Slack, sinceLastCapture: TimeSpan.FromMilliseconds(15)));
    }

    [Fact]
    public void Fills_the_gap_once_windows_has_stopped_delivering_sound()
    {
        var behind = BytesPerSecond * 9 / 10;

        Assert.True(SilencePadding.BytesNeeded(TimeSpan.FromSeconds(1), behind, BytesPerSecond, 4, Slack, sinceLastCapture: TimeSpan.FromMilliseconds(150)) > 0);
    }
}
