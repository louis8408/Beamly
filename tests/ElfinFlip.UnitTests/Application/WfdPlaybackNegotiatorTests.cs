using System.Net;
using ElfinFlip.Application.Negotiation;
using ElfinFlip.Domain.Rtsp;
using ElfinFlip.Domain.Wfd;
using ElfinFlip.UnitTests.Domain;
using ElfinFlip.UnitTests.Fakes;

namespace ElfinFlip.UnitTests.Application;

public sealed class WfdPlaybackNegotiatorTests
{
    private static readonly IPAddress Us = IPAddress.Parse("192.168.137.1");
    private static readonly WfdStreamFormat Format =
        WfdStreamFormat.Choose(WfdSinkCapabilitiesTests.ParseProjectorReply(), CeaResolution.FullHd1080p30)!;

    private static async Task<WfdControlChannel> AfterCapabilityExchangeAsync(FakeSinkConnection sink)
    {
        var channel = new WfdControlChannel(sink);
        var caps = await new WfdSourceNegotiator().RunCapabilityExchangeAsync(channel, CancellationToken.None);
        Assert.True(caps.Succeeded, caps.FailureReason);
        return channel;
    }

    [Fact]
    public async Task Start_sends_M4_and_M5_then_answers_the_sinks_SETUP_and_PLAY()
    {
        var sink = new FakeSinkConnection();
        var channel = await AfterCapabilityExchangeAsync(sink);

        var start = await new WfdPlaybackNegotiator().StartAsync(channel, Format, Us, 1010, CancellationToken.None);

        Assert.True(start.Succeeded, start.FailureReason);
        Assert.False(string.IsNullOrEmpty(start.SessionId));

        var m4 = sink.Received.Single(m => m.Method == "SET_PARAMETER" && m.Body.Contains("wfd_video_formats", StringComparison.Ordinal));
        Assert.Contains("wfd_video_formats: 00 00 01 04 00000080", m4.Body, StringComparison.Ordinal);
        Assert.Contains("wfd_client_rtp_ports: RTP/AVP/UDP;unicast 1010 0 mode=play", m4.Body, StringComparison.Ordinal);
        Assert.Contains("wfd_presentation_URL: rtsp://192.168.137.1/wfd1.0/streamid=0 none", m4.Body, StringComparison.Ordinal);
        Assert.Equal(3, m4.CSeq);

        var setupReply = sink.Received.Single(m => m.IsResponse && m.GetHeader("Transport") is not null);
        Assert.Contains("client_port=1010", setupReply.GetHeader("Transport"), StringComparison.Ordinal);
        Assert.StartsWith(start.SessionId, setupReply.GetHeader("Session"), StringComparison.Ordinal);

        var playReply = sink.Received[^1];
        Assert.Equal(200, playReply.StatusCode);
        Assert.Equal(start.SessionId, playReply.GetHeader("Session"));
    }

    [Fact]
    public async Task Start_fails_when_the_sink_rejects_the_format()
    {
        var script = new ProjectorScript();
        var sink = new FakeSinkConnection(m => m.Method == "SET_PARAMETER"
            ? [RtspMessage.Response(415, "Unsupported Media Type", m.CSeq!.Value)]
            : script.Respond(m));
        var channel = await AfterCapabilityExchangeAsync(sink);

        var start = await new WfdPlaybackNegotiator().StartAsync(channel, Format, Us, 1010, CancellationToken.None);

        Assert.False(start.Succeeded);
        Assert.Contains("415", start.FailureReason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Play_sends_keep_alives_and_tears_down_when_we_stop()
    {
        var sink = new FakeSinkConnection();
        var channel = await AfterCapabilityExchangeAsync(sink);
        var negotiator = new WfdPlaybackNegotiator();
        var start = await negotiator.StartAsync(channel, Format, Us, 1010, CancellationToken.None);

        var outcome = await negotiator.PlayUntilStoppedAsync(
            channel, start.SessionId!, TimeSpan.FromMilliseconds(40), Task.Delay(300), CancellationToken.None);

        Assert.Equal(PlaybackOutcome.StoppedBySource, outcome);
        var keepAlives = sink.Received.Where(m => m.Method == "GET_PARAMETER" && m.Body.Length == 0).ToList();
        Assert.NotEmpty(keepAlives);
        Assert.All(keepAlives, k => Assert.Equal(start.SessionId, k.GetHeader("Session")));
        Assert.Contains(sink.Received, m => m.Body.Contains("wfd_trigger_method: TEARDOWN", StringComparison.Ordinal));
        Assert.Contains(channel.GetTranscript(), t => t.Message.Method == "TEARDOWN");
    }

    [Fact]
    public async Task Play_ends_when_the_sink_tears_down()
    {
        var sink = new FakeSinkConnection();
        var channel = await AfterCapabilityExchangeAsync(sink);
        var negotiator = new WfdPlaybackNegotiator();
        var start = await negotiator.StartAsync(channel, Format, Us, 1010, CancellationToken.None);

        sink.SinkSends(RtspMessage.Request("TEARDOWN", ProjectorScript.StreamUri, 9, [new("Session", start.SessionId!)]));
        var outcome = await negotiator.PlayUntilStoppedAsync(
            channel, start.SessionId!, TimeSpan.FromSeconds(30), Task.Delay(Timeout.Infinite), CancellationToken.None);

        Assert.Equal(PlaybackOutcome.StoppedBySink, outcome);
        Assert.Contains(sink.Received, m => m.IsResponse && m.CSeq == 9 && m.StatusCode == 200);
    }

    [Fact]
    public async Task Play_ends_when_the_sink_disconnects()
    {
        var sink = new FakeSinkConnection();
        var channel = await AfterCapabilityExchangeAsync(sink);
        var negotiator = new WfdPlaybackNegotiator();
        var start = await negotiator.StartAsync(channel, Format, Us, 1010, CancellationToken.None);

        sink.SinkSends(null!);
        var outcome = await negotiator.PlayUntilStoppedAsync(
            channel, start.SessionId!, TimeSpan.FromSeconds(30), Task.Delay(Timeout.Infinite), CancellationToken.None);

        Assert.Equal(PlaybackOutcome.SinkDisconnected, outcome);
    }
}
