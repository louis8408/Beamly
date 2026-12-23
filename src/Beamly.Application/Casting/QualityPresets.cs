using Beamly.Domain.Wfd;

namespace Beamly.Application.Casting;

/// <summary>A resolution and bitrate pairing offered to the user.</summary>
public sealed record QualityPreset(string Key, string Label, CeaResolution Resolution, int BitrateKbps);

public static class QualityPresets
{
    public static IReadOnlyList<QualityPreset> All { get; } =
    [
        new("1080p30", "1080p, 30 fps", CeaResolution.FullHd1080p30, 8000),
        new("1080p60", "1080p, 60 fps", CeaResolution.FullHd1080p60, 12000),
        new("720p60", "720p, 60 fps", CeaResolution.Hd720p60, 6000),
        new("720p30", "720p, 30 fps (weak Wi-Fi)", CeaResolution.Hd720p30, 4000),
    ];

    public static QualityPreset Default => All[0];

    public static QualityPreset? Find(string key) =>
        All.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
}
