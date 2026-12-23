namespace ElfinFlip.Domain.Wfd;

/// <summary>Resolutions in the Wi-Fi Display CEA resolution/refresh-rate bitmap (bit index = value).</summary>
public enum CeaResolution
{
    Vga480p60 = 0,
    Ntsc480p60 = 1,
    Ntsc480i60 = 2,
    Pal576p50 = 3,
    Pal576i50 = 4,
    Hd720p30 = 5,
    Hd720p60 = 6,
    FullHd1080p30 = 7,
    FullHd1080p60 = 8,
    FullHd1080i60 = 9,
}

/// <summary>One H.264 entry from <c>wfd_video_formats</c>.</summary>
public sealed record H264Codec(byte Profile, byte Level, uint CeaMask, uint VesaMask, uint HandheldMask)
{
    public const byte ConstrainedBaselineProfile = 0x01;
    public const byte ConstrainedHighProfile = 0x02;

    public bool IsConstrainedHigh => Profile == ConstrainedHighProfile;

    public bool Supports(CeaResolution resolution) => (CeaMask & (1u << (int)resolution)) != 0;
}

/// <summary>One entry from <c>wfd_audio_codecs</c>, e.g. <c>LPCM 00000003 00</c>.</summary>
public sealed record WfdAudioCodec(string Format, uint Modes, byte Latency);
