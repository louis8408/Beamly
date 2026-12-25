using System.Net;
using Beamly.Domain.Wfd;
using Beamly.Domain.Ports;
using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

/// <summary>
/// The encoder settings that keep keyframes small; pacing itself is done by <see cref="PacedUdpRelay"/>.
/// </summary>
public sealed class FfmpegArgumentsTests
{
    private static readonly WfdStreamFormat FullHd60 =
        new(CeaResolution.FullHd1080p60, 1920, 1080, 60, H264Codec.ConstrainedBaselineProfile, 0x10);

    private static List<string> Build(int kbps) =>
        [
            .. FfmpegArguments.Build(
                new ScreenStreamRequest(IPAddress.Parse("192.168.137.247"), 1010, FullHd60, kbps),
                new FfmpegStreamerOptions(),
                new IPEndPoint(IPAddress.Loopback, 50123)),
        ];

    private static List<string> Build(int kbps, StreamTuning tuning) =>
        [
            .. FfmpegArguments.Build(
                new ScreenStreamRequest(IPAddress.Parse("192.168.137.247"), 1010, FullHd60, kbps, tuning),
                new FfmpegStreamerOptions(),
                new IPEndPoint(IPAddress.Loopback, 50123)),
        ];

    private static string ValueAfter(List<string> args, string option) => args[args.IndexOf(option) + 1];

    [Fact]
    public void Sends_to_the_local_pacing_relay_not_straight_to_the_projector()
    {
        var url = Build(12000)[^1];

        Assert.Equal("udp://127.0.0.1:50123?pkt_size=1328", url);
    }

    [Fact]
    public void Still_wraps_the_transport_stream_in_rtp_as_miracast_sinks_expect()
    {
        var args = Build(12000);

        Assert.Equal("rtp_mpegts", args[args.LastIndexOf("-f") + 1]);
    }

    /// <summary>
    /// ffmpeg holds sound frames back to fill bigger packets; measured on the RTP output, sound then arrived on
    /// average 5 ms (at worst 21 ms) after its play time, heard as blips. One frame per packet is never late.
    /// </summary>
    [Fact]
    public void Sends_each_sound_frame_in_its_own_packet_so_none_arrives_late() =>
        Assert.Equal("pes_payload_size=0", ValueAfter(Build(12000), "-mpegts_muxer_options"));

    [Fact]
    public void Sends_no_rtcp_reports_because_they_would_be_relayed_to_the_video_port()
    {
        var args = Build(12000);

        Assert.Equal("rtpflags=skip_rtcp", args[args.IndexOf("-rtp_muxer_options") + 1]);
    }

    [Fact]
    public void Sends_whole_keyframes_because_the_projector_cannot_decode_intra_refresh()
    {
        var args = Build(12000);

        Assert.Equal("1", ValueAfter(args, "-forced-idr"));
        Assert.DoesNotContain("-intra-refresh", args);
    }

    [Theory]
    [InlineData(12000, "600k")]
    [InlineData(8000, "400k")]
    [InlineData(4000, "200k")]
    public void Limits_the_encoder_buffer_to_a_twentieth_of_a_second_so_keyframes_stay_small(int kbps, string bufsize) =>
        Assert.Equal(bufsize, ValueAfter(Build(kbps), "-bufsize"));

    [Fact]
    public void Sizes_the_encoder_buffer_from_the_tuned_keyframe_size() =>
        Assert.Equal("960k", ValueAfter(Build(12000, new StreamTuning(KeyframeBufferMs: 80)), "-bufsize"));

    [Theory]
    [InlineData(0, "0")]
    [InlineData(100, "0.1")]
    [InlineData(250, "0.25")]
    public void Gives_the_projector_the_tuned_playback_buffer(int bufferMs, string seconds)
    {
        var args = Build(12000, new StreamTuning(ProjectorBufferMs: bufferMs));

        Assert.Equal(seconds, ValueAfter(args, "-muxdelay"));
        Assert.Equal(seconds, ValueAfter(args, "-muxpreload"));
    }

    [Theory]
    [InlineData(PictureFit.Fit, "scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2,format=yuv420p")]
    [InlineData(PictureFit.Fill, "scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080,format=yuv420p")]
    [InlineData(PictureFit.Stretch, "scale=1920:1080,setsar=1,format=yuv420p")]
    public void Shapes_the_picture_as_chosen(PictureFit fit, string filter) =>
        Assert.EndsWith(filter, ValueAfter(Build(12000, new StreamTuning(Picture: fit)), "-vf"), StringComparison.Ordinal);

    [Fact]
    public void Sends_a_keyframe_every_tuned_number_of_seconds() =>
        Assert.Equal("180", ValueAfter(Build(12000, new StreamTuning(KeyframeIntervalSeconds: 3)), "-g"));

    [Fact]
    public void Paces_the_relay_at_the_tuned_multiple_of_the_bitrate() =>
        Assert.Equal(36_000_000, FfmpegScreenStreamer.PacedBitsPerSecond(
            new ScreenStreamRequest(IPAddress.Loopback, 1010, FullHd60, 12000, new StreamTuning(PaceMultiplier: 3))));
}
