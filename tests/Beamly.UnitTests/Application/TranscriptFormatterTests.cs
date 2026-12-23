using Beamly.Application.Negotiation;
using Beamly.Domain.Rtsp;

namespace Beamly.UnitTests.Application;

public sealed class TranscriptFormatterTests
{
    [Fact]
    public void Labels_the_direction_and_includes_the_message()
    {
        var request = RtspMessage.Request("OPTIONS", "*", 1, [new KeyValuePair<string, string>("Require", RtspMessage.WfdRequire)]);

        var text = TranscriptFormatter.Describe(new TranscriptEntry(MessageDirection.SourceToSink, request));

        Assert.StartsWith(">>> PC -> projector\nOPTIONS * RTSP/1.0", text, StringComparison.Ordinal);
        Assert.Contains("Require: org.wfa.wfd1.0", text, StringComparison.Ordinal);
        Assert.False(text.EndsWith('\n'), "trailing blank lines are trimmed");
    }

    [Fact]
    public void Labels_messages_from_the_projector()
    {
        var response = RtspMessage.Response(200, "OK", 1);

        Assert.StartsWith("<<< projector -> PC\n", TranscriptFormatter.Describe(new TranscriptEntry(MessageDirection.SinkToSource, response)), StringComparison.Ordinal);
    }
}
