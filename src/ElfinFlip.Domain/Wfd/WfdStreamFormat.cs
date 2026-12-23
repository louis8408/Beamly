using System.Globalization;

namespace ElfinFlip.Domain.Wfd;

/// <summary>The one video mode the source commits to in M4 and then encodes.</summary>
public sealed record WfdStreamFormat(CeaResolution Resolution, int Width, int Height, int FramesPerSecond, byte Profile, byte Level)
{
    // H.264 level bits as used by wfd_video_formats (ascending capability).
    private const byte Level31 = 0x01;
    private const byte Level32 = 0x02;
    private const byte Level40 = 0x04;
    private const byte Level41 = 0x08;
    private const byte Level42 = 0x10;

    private static readonly Dictionary<CeaResolution, (int Width, int Height, int Fps, byte Level)> Progressive = new()
    {
        [CeaResolution.Vga480p60] = (640, 480, 60, Level31),
        [CeaResolution.Ntsc480p60] = (720, 480, 60, Level31),
        [CeaResolution.Pal576p50] = (720, 576, 50, Level31),
        [CeaResolution.Hd720p30] = (1280, 720, 30, Level31),
        [CeaResolution.Hd720p60] = (1280, 720, 60, Level32),
        [CeaResolution.FullHd1080p30] = (1920, 1080, 30, Level40),
        [CeaResolution.FullHd1080p60] = (1920, 1080, 60, Level42),
    };

    private static readonly CeaResolution[] Fallbacks = [CeaResolution.Hd720p30, CeaResolution.Vga480p60];

    /// <summary>Picks a Constrained Baseline mode the sink supports, preferring <paramref name="preferred"/>.</summary>
    public static WfdStreamFormat? Choose(WfdSinkCapabilities capabilities, CeaResolution preferred)
    {
        foreach (var resolution in Fallbacks.Prepend(preferred).Distinct())
        {
            if (!Progressive.TryGetValue(resolution, out var mode))
            {
                continue;
            }

            var offered = capabilities.VideoCodecs.Any(c =>
                c.Profile == H264Codec.ConstrainedBaselineProfile && c.Level >= mode.Level && c.Supports(resolution));
            if (offered)
            {
                return new WfdStreamFormat(resolution, mode.Width, mode.Height, mode.Fps, H264Codec.ConstrainedBaselineProfile, mode.Level);
            }
        }

        return null;
    }

    /// <summary>The value of <c>wfd_video_formats</c> to send in M4.</summary>
    public string ToVideoFormatsParameter() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"00 00 {Profile:x2} {Level:x2} {1u << (int)Resolution:x8} 00000000 00000000 00 0000 0000 00 none none");

    /// <summary>H.264 level as x264/ffmpeg spell it, e.g. "4.0".</summary>
    public string EncoderLevel => Level switch
    {
        Level31 => "3.1",
        Level32 => "3.2",
        Level40 => "4.0",
        Level41 => "4.1",
        Level42 => "4.2",
        _ => throw new InvalidOperationException($"Unknown H.264 level bit 0x{Level:x2}."),
    };
}
