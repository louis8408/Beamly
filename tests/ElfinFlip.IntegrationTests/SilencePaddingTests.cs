using ElfinFlip.Infrastructure.Streaming;

namespace ElfinFlip.IntegrationTests;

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
        var bytes = SilencePadding.BytesNeeded(TimeSpan.FromSeconds(1), 0, BytesPerSecond, blockAlign: 4, Slack);

        Assert.Equal(BytesPerSecond - (BytesPerSecond * 60 / 1000), bytes);
    }

    [Fact]
    public void Pads_nothing_while_real_audio_keeps_up()
    {
        Assert.Equal(0, SilencePadding.BytesNeeded(TimeSpan.FromSeconds(1), BytesPerSecond, BytesPerSecond, 4, Slack));
    }

    [Fact]
    public void Always_pads_whole_sample_frames()
    {
        var bytes = SilencePadding.BytesNeeded(TimeSpan.FromMilliseconds(333), 7, BytesPerSecond, 4, Slack);

        Assert.Equal(0, bytes % 4);
    }
}
