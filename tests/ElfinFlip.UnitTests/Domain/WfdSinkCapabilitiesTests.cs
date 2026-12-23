using ElfinFlip.Domain.Rtsp;
using ElfinFlip.Domain.Wfd;
using ElfinFlip.TestFixtures;

namespace ElfinFlip.UnitTests.Domain;

public sealed class WfdSinkCapabilitiesTests
{
    internal static WfdSinkCapabilities ParseProjectorReply()
    {
        var parser = new RtspStreamParser();
        parser.Append(System.Text.Encoding.Latin1.GetBytes(ProjectorCapture.SinkM3Response));
        parser.TryRead(out var message);
        return WfdSinkCapabilities.FromParameters(WfdParameterList.Parse(message!.Body));
    }

    [Fact]
    public void Reads_all_ten_H264_entries_from_the_projector()
    {
        var caps = ParseProjectorReply();

        Assert.Equal(10, caps.VideoCodecs.Count);
        Assert.Equal(5, caps.VideoCodecs.Count(c => c.IsConstrainedHigh));
        Assert.Equal(H264Codec.ConstrainedHighProfile, caps.VideoCodecs[0].Profile);
        Assert.Equal(0x10, caps.VideoCodecs[0].Level);
        Assert.Equal(0x0001FFFFu, caps.VideoCodecs[0].CeaMask);
        Assert.True(caps.VideoCodecs[0].Supports(CeaResolution.FullHd1080p30));
        Assert.True(caps.VideoCodecs[0].Supports(CeaResolution.FullHd1080p60));
    }

    [Fact]
    public void Reads_audio_rtp_port_and_optional_features()
    {
        var caps = ParseProjectorReply();

        Assert.Equal(["LPCM", "AAC"], caps.AudioCodecs.Select(a => a.Format));
        Assert.Equal(3u, caps.AudioCodecs[0].Modes);
        Assert.Equal(1010, caps.RtpPort);
        Assert.False(caps.SupportsUibc);
        Assert.Null(caps.ContentProtection);
        Assert.True(caps.HasDisplayEdid);
    }

    [Fact]
    public void Treats_missing_and_none_values_as_unsupported()
    {
        var caps = WfdSinkCapabilities.FromParameters(new Dictionary<string, string>
        {
            ["wfd_video_formats"] = "none",
            ["wfd_content_protection"] = "none",
            ["wfd_display_edid"] = "none",
        });

        Assert.Empty(caps.VideoCodecs);
        Assert.Empty(caps.AudioCodecs);
        Assert.Null(caps.RtpPort);
        Assert.Null(caps.ContentProtection);
        Assert.False(caps.HasDisplayEdid);
    }
}
