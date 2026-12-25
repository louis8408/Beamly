using System.Text.Json;
using System.Text.Json.Serialization;
using Beamly.Domain.Ports;

namespace Beamly.Infrastructure.Settings;

/// <summary>Keeps the user's settings in a small JSON file.</summary>
public sealed class JsonUserSettingsStore(string filePath) : IUserSettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public UserSettings Load()
    {
        try
        {
            return File.Exists(filePath)
                ? JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(filePath), Json) ?? new UserSettings()
                : new UserSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new UserSettings(); // a damaged or locked file must not stop the app from starting
        }
    }

    public void Save(UserSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        var temp = filePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Json));
        File.Move(temp, filePath, overwrite: true);
    }
}
