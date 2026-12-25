using Beamly.Domain.Ports;
using Beamly.Infrastructure.Settings;

namespace Beamly.IntegrationTests;

public sealed class UserSettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"beamly-settings-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Starts_empty_when_there_is_no_file() =>
        Assert.Equal(new UserSettings(), new JsonUserSettingsStore(FilePath).Load());

    [Fact]
    public void Saves_and_loads_the_receiver_and_quality()
    {
        new JsonUserSettingsStore(FilePath).Save(new UserSettings("Bedroom Elfin Flip", "720p30"));

        Assert.Equal(new UserSettings("Bedroom Elfin Flip", "720p30"), new JsonUserSettingsStore(FilePath).Load());
    }

    [Fact]
    public void Starts_empty_when_the_file_is_damaged()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ not json");

        Assert.Equal(new UserSettings(), new JsonUserSettingsStore(FilePath).Load());
    }

    [Fact]
    public void Saves_and_loads_who_runs_the_connection()
    {
        new JsonUserSettingsStore(FilePath).Save(new UserSettings("Bedroom Elfin Flip", ConnectionOwner: LinkOwner.ThisPc));

        Assert.Equal(LinkOwner.ThisPc, new JsonUserSettingsStore(FilePath).Load().ConnectionOwner);
    }

    [Fact]
    public void Saves_and_loads_the_stream_tuning()
    {
        var tuning = new StreamTuning(KeyframeBufferMs: 80, KeyframeIntervalSeconds: 2, PaceMultiplier: 2.5, MaxDelayMs: 400, Picture: PictureFit.Fill);
        new JsonUserSettingsStore(FilePath).Save(new UserSettings(Tuning: tuning));

        Assert.Equal(tuning, new JsonUserSettingsStore(FilePath).Load().Tuning);
    }
}
