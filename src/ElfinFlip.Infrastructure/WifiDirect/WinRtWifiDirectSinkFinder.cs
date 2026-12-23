using ElfinFlip.Domain.Ports;
using Windows.Devices.Enumeration;
using Windows.Devices.WiFiDirect;

namespace ElfinFlip.Infrastructure.WifiDirect;

/// <summary>Enumerates nearby Wi-Fi Direct peers (association endpoints) for a fixed time.</summary>
public sealed class WinRtWifiDirectSinkFinder : IWifiDirectSinkFinder
{
    public async Task<IReadOnlyList<WfdSinkInfo>> DiscoverAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        var found = new Dictionary<string, WfdSinkInfo>(StringComparer.Ordinal);
        var gate = new object();
        var watcher = DeviceInformation.CreateWatcher(
            WiFiDirectDevice.GetDeviceSelector(WiFiDirectDeviceSelectorType.AssociationEndpoint));

        watcher.Added += (_, info) =>
        {
            lock (gate)
            {
                found[info.Id] = new WfdSinkInfo(info.Id, info.Name, info.Pairing.IsPaired);
            }
        };
        watcher.Updated += (_, _) => { /* names do not change while we look */ };
        watcher.Removed += (_, update) =>
        {
            lock (gate)
            {
                found.Remove(update.Id);
            }
        };

        watcher.Start();
        try
        {
            await Task.Delay(duration, cancellationToken);
        }
        finally
        {
            watcher.Stop();
        }

        lock (gate)
        {
            return [.. found.Values.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)];
        }
    }
}
