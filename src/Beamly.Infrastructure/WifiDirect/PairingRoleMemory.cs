using System.Text.Json;
using System.Text.Json.Serialization;
using Beamly.Domain.Ports;

namespace Beamly.Infrastructure.WifiDirect;

/// <summary>
/// Remembers, per receiver, which side was asked to run the Wi-Fi Direct group when Beamly paired with it.
/// Windows reuses that role for as long as the pairing exists, so a changed choice needs a fresh pairing.
/// </summary>
internal sealed class PairingRoleMemory(string filePath)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>
    /// Whether an existing pairing has to be removed so <paramref name="wanted"/> takes effect. A pairing Beamly
    /// knows nothing about was made by an older Beamly (or Windows), with this PC in charge.
    /// </summary>
    public static bool MustPairAgain(bool isPaired, LinkOwner? remembered, LinkOwner wanted) =>
        isPaired && (remembered ?? LinkOwner.ThisPc) != wanted;

    public LinkOwner? Recall(string sinkId) => Load().TryGetValue(sinkId, out var owner) ? owner : null;

    public void Remember(string sinkId, LinkOwner owner)
    {
        var all = Load();
        all[sinkId] = owner;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        var temp = filePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(all, Json));
        File.Move(temp, filePath, overwrite: true);
    }

    private Dictionary<string, LinkOwner> Load()
    {
        try
        {
            return File.Exists(filePath)
                ? JsonSerializer.Deserialize<Dictionary<string, LinkOwner>>(File.ReadAllText(filePath), Json) ?? []
                : [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return []; // unknown: treated like a pairing made with this PC in charge
        }
    }
}
