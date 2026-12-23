using System.Net;
using System.Net.Sockets;
using Beamly.Domain.Ports;
using Beamly.Domain.Wfd;
using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

/// <summary>
/// Runs the real ffmpeg against the real desktop and checks that what arrives on UDP is
/// RTP (v2, payload type 33 = MP2T) carrying MPEG-TS packets — what the projector expects on port 1010.
/// Needs an interactive desktop and ffmpeg, so CI skips the Desktop category.
/// </summary>
[Trait("Category", "Desktop")]
public sealed class FfmpegScreenStreamerTests
{
    private static readonly WfdStreamFormat Hd720p30 =
        new(CeaResolution.Hd720p30, 1280, 720, 30, H264Codec.ConstrainedBaselineProfile, 0x01);

    [Theory]
    [InlineData(VideoEncoder.X264)]
    [InlineData(VideoEncoder.Nvenc)]
    public async Task Sends_RTP_MPEG_TS_to_the_requested_port(VideoEncoder encoder)
    {
        using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)receiver.Client.LocalEndPoint!).Port;
        var streamer = new FfmpegScreenStreamer(new FfmpegStreamerOptions(Encoder: encoder));

        await using var cast = await streamer.StartAsync(
            new ScreenStreamRequest(IPAddress.Loopback, port, Hd720p30, BitrateKbps: 4000), CancellationToken.None);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        UdpReceiveResult packet;
        try
        {
            packet = await receiver.ReceiveAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            Assert.Fail($"No RTP within 15 s. Is the screen on? (Screen capture gets no frames while the display sleeps.) ffmpeg said: {cast.FailureDetail}");
            throw;
        }

        var b = packet.Buffer;
        Assert.Equal(0x80, b[0] & 0xC0);       // RTP version 2
        Assert.Equal(33, b[1] & 0x7F);         // payload type MP2T
        Assert.Equal(0x47, b[12]);             // first MPEG-TS sync byte after the 12-byte RTP header
        Assert.Equal(0, (b.Length - 12) % 188); // whole TS packets only
        Assert.False(cast.Completion.IsCompleted, cast.FailureDetail);
    }

    [Fact]
    public async Task Stops_ffmpeg_when_disposed()
    {
        var streamer = new FfmpegScreenStreamer(new FfmpegStreamerOptions(Encoder: VideoEncoder.X264));
        var cast = await streamer.StartAsync(
            new ScreenStreamRequest(IPAddress.Loopback, 9, Hd720p30, BitrateKbps: 2000), CancellationToken.None);

        await cast.DisposeAsync();

        Assert.True(cast.Completion.IsCompleted);
    }
}
