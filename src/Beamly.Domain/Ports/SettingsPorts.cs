namespace Beamly.Domain.Ports;

/// <summary>What the user chose last time: the receiver, the quality preset key, who runs the connection and the advanced tuning.</summary>
public sealed record UserSettings(string? ReceiverName = null, string? QualityKey = null, LinkOwner? ConnectionOwner = null, StreamTuning? Tuning = null);

public interface IUserSettingsStore
{
    /// <summary>The saved settings, or empty settings when none are saved or they cannot be read.</summary>
    UserSettings Load();

    void Save(UserSettings settings);
}
