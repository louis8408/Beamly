using Beamly.Application.Casting;
using Beamly.Domain.Wfd;

namespace Beamly.UnitTests.Application;

public sealed class QualityPresetsTests
{
    [Fact]
    public void Defaults_to_1080p30_at_8_mbps()
    {
        Assert.Equal(new QualityPreset("1080p30", "1080p, 30 fps", CeaResolution.FullHd1080p30, 8000), QualityPresets.Default);
        Assert.Same(QualityPresets.Default, QualityPresets.All[0]);
    }

    [Theory]
    [InlineData("1080p60", CeaResolution.FullHd1080p60, 12000)]
    [InlineData("720p60", CeaResolution.Hd720p60, 6000)]
    [InlineData("720P30", CeaResolution.Hd720p30, 4000)]
    public void Finds_a_preset_by_its_key_ignoring_case(string key, CeaResolution resolution, int kbps)
    {
        var preset = QualityPresets.Find(key);

        Assert.Equal(resolution, preset!.Resolution);
        Assert.Equal(kbps, preset.BitrateKbps);
    }

    [Fact]
    public void Returns_null_for_an_unknown_key() => Assert.Null(QualityPresets.Find("4k"));

    [Fact]
    public void Keys_and_labels_are_unique()
    {
        Assert.Equal(QualityPresets.All.Count, QualityPresets.All.Select(p => p.Key).Distinct().Count());
        Assert.Equal(QualityPresets.All.Count, QualityPresets.All.Select(p => p.Label).Distinct().Count());
    }
}
