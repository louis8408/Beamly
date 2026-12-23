using ElfinFlip.Application.Negotiation;
using ElfinFlip.Domain.Rtsp;
using ElfinFlip.UnitTests.Fakes;

namespace ElfinFlip.UnitTests.Application;

public sealed class WfdSourceNegotiatorTests
{
    private static readonly CancellationToken Timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token;

    [Fact]
    public async Task Completes_the_exchange_with_the_projectors_real_replies()
    {
        var sink = new FakeSinkConnection();

        var result = await new WfdSourceNegotiator().RunCapabilityExchangeAsync(sink, Timeout);

        Assert.True(result.Succeeded, result.FailureReason);
        Assert.Equal(1010, result.Capabilities!.RtpPort);
        Assert.Equal(10, result.Capabilities.VideoCodecs.Count);
    }

    [Fact]
    public async Task Sends_M1_then_answers_M2_then_sends_M3_in_order()
    {
        var sink = new FakeSinkConnection();

        await new WfdSourceNegotiator().RunCapabilityExchangeAsync(sink, Timeout);

        Assert.Collection(
            sink.Received,
            m1 =>
            {
                Assert.Equal("OPTIONS * RTSP/1.0", m1.StartLine);
                Assert.Equal(RtspMessage.WfdRequire, m1.GetHeader("Require"));
                Assert.Equal(1, m1.CSeq);
            },
            m2Reply =>
            {
                Assert.Equal(200, m2Reply.StatusCode);
                Assert.Equal(2, m2Reply.CSeq); // echoes the sink's CSeq
                Assert.Contains("GET_PARAMETER", m2Reply.GetHeader("Public"), StringComparison.Ordinal);
            },
            m3 =>
            {
                Assert.Equal("GET_PARAMETER rtsp://localhost/wfd1.0 RTSP/1.0", m3.StartLine);
                Assert.Equal(2, m3.CSeq);
                Assert.Contains("wfd_client_rtp_ports", m3.Body, StringComparison.Ordinal);
            });
    }

    [Fact]
    public async Task Records_every_message_in_the_transcript()
    {
        var result = await new WfdSourceNegotiator().RunCapabilityExchangeAsync(new FakeSinkConnection(), Timeout);

        Assert.Equal(
            [
                MessageDirection.SourceToSink, MessageDirection.SinkToSource, MessageDirection.SinkToSource,
                MessageDirection.SourceToSink, MessageDirection.SourceToSink, MessageDirection.SinkToSource,
            ],
            result.Transcript.Select(t => t.Direction));
    }

    [Fact]
    public async Task Reports_failure_when_the_sink_hangs_up()
    {
        var sink = new FakeSinkConnection(_ => [null]);

        var result = await new WfdSourceNegotiator().RunCapabilityExchangeAsync(sink, Timeout);

        Assert.False(result.Succeeded);
        Assert.Contains("closed", result.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Reports_failure_when_the_sink_rejects_M1()
    {
        var sink = new FakeSinkConnection(m => [RtspMessage.Response(406, "Not Acceptable", m.CSeq!.Value)]);

        var result = await new WfdSourceNegotiator().RunCapabilityExchangeAsync(sink, Timeout);

        Assert.False(result.Succeeded);
        Assert.Contains("406", result.FailureReason, StringComparison.Ordinal);
    }
}
