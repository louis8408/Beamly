using ElfinFlip.Domain.Wfd;

namespace ElfinFlip.UnitTests.Domain;

public sealed class WfdStreamFormatTests
{
    private static readonly WfdSinkCapabilities Projector = WfdSinkCapabilitiesTests.ParseProjectorReply();

    [Fact]
    public void Picks_baseline_1080p30_on_the_projector()
    {
        var format = WfdStreamFormat.Choose(Projector, CeaResolution.FullHd1080p30);

        Assert.NotNull(format);
        Assert.Equal((1920, 1080, 30), (format.Width, format.Height, format.FramesPerSecond));
        Assert.Equal(H264Codec.ConstrainedBaselineProfile, format.Profile);
        Assert.Equal(0x04, format.Level); // level 4.0 is enough for 1080p30
        Assert.Equal("4.0", format.EncoderLevel);
    }

    [Fact]
    public void Picks_720p60_with_level_3_2()
    {
        var format = WfdStreamFormat.Choose(Projector, CeaResolution.Hd720p60);

        Assert.Equal((1280, 720, 60), (format!.Width, format.Height, format.FramesPerSecond));
        Assert.Equal("3.2", format.EncoderLevel);
    }

    [Fact]
    public void Falls_back_to_720p30_when_the_preferred_mode_is_not_offered()
    {
        var only720 = Projector with
        {
            VideoCodecs = [new H264Codec(H264Codec.ConstrainedBaselineProfile, 0x01, 1u << (int)CeaResolution.Hd720p30, 0, 0)],
        };

        var format = WfdStreamFormat.Choose(only720, CeaResolution.FullHd1080p30);

        Assert.Equal(CeaResolution.Hd720p30, format!.Resolution);
    }

    [Fact]
    public void Returns_null_when_the_sink_offers_no_baseline_mode_we_can_encode()
    {
        var none = Projector with { VideoCodecs = [] };

        Assert.Null(WfdStreamFormat.Choose(none, CeaResolution.FullHd1080p30));
    }

    [Fact]
    public void Formats_the_M4_video_parameter_with_a_single_CEA_bit()
    {
        var format = WfdStreamFormat.Choose(Projector, CeaResolution.FullHd1080p30)!;

        Assert.Equal("00 00 01 04 00000080 00000000 00000000 00 0000 0000 00 none none", format.ToVideoFormatsParameter());
    }
}
