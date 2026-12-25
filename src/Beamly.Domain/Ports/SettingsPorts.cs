namespace Beamly.Domain.Ports;

/// <summary>What the user chose last time: the receiver, the quality preset key and who runs the connection.</summary>
public sealed record UserSettings(string? ReceiverName = null, string? QualityKey = null, LinkOwner? ConnectionOwner = null);

public interface IUserSettingsStore
{
    /// <summary>The saved settings, or empty settings when none are saved or they cannot be read.</summary>
    UserSettings Load();

    void Save(UserSettings settings);
}
