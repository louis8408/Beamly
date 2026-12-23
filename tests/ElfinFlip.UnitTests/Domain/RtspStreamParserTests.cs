using System.Text;
using ElfinFlip.Domain.Rtsp;
using ElfinFlip.TestFixtures;

namespace ElfinFlip.UnitTests.Domain;

public sealed class RtspStreamParserTests
{
    [Fact]
    public void Reads_the_projectors_M3_response_with_its_body()
    {
        var parser = new RtspStreamParser();
        parser.Append(Encoding.Latin1.GetBytes(ProjectorCapture.SinkM3Response));

        Assert.True(parser.TryRead(out var message));
        Assert.NotNull(message);
        Assert.True(message.IsResponse);
        Assert.Equal(200, message.StatusCode);
        Assert.Equal(2, message.CSeq);
        Assert.StartsWith("wfd_audio_codecs: LPCM", message.Body, StringComparison.Ordinal);
        Assert.Equal(1326, Encoding.Latin1.GetByteCount(message.Body));
    }

    [Fact]
    public void Waits_for_the_whole_body_when_it_arrives_in_pieces()
    {
        var bytes = Encoding.Latin1.GetBytes(ProjectorCapture.SinkM3Response);
        var parser = new RtspStreamParser();

        for (var i = 0; i < bytes.Length - 1; i += 97)
        {
            parser.Append(bytes.AsSpan(i, Math.Min(97, bytes.Length - 1 - i)));
            Assert.False(parser.TryRead(out _));
        }

        parser.Append(bytes.AsSpan(bytes.Length - 1));
        Assert.True(parser.TryRead(out var message));
        Assert.Equal(200, message!.StatusCode);
    }

    [Fact]
    public void Splits_back_to_back_messages_in_one_segment()
    {
        var parser = new RtspStreamParser();
        parser.Append(Encoding.Latin1.GetBytes(ProjectorCapture.SinkM1Response + ProjectorCapture.SinkM2Request));

        Assert.True(parser.TryRead(out var first));
        Assert.True(parser.TryRead(out var second));
        Assert.False(parser.TryRead(out _));

        Assert.True(first!.IsResponse);
        Assert.Equal("OPTIONS", second!.Method);
        Assert.Equal(RtspMessage.WfdRequire, second.GetHeader("require"));
    }

    [Fact]
    public void Accepts_bare_LF_line_endings()
    {
        var parser = new RtspStreamParser();
        parser.Append(Encoding.Latin1.GetBytes("OPTIONS * RTSP/1.0\nCSeq: 7\n\n"));

        Assert.True(parser.TryRead(out var message));
        Assert.Equal(7, message!.CSeq);
    }
}
