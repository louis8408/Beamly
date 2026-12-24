using Beamly.Domain.Ports;
using Beamly.Domain.Wfd;

namespace Beamly.Application.Connection;

/// <summary>Lists nearby receivers by name, advertising as a Miracast source while it looks.</summary>
public sealed class ReceiverScanner(IWfdSourceAdvertiser advertiser, IWifiDirectSinkFinder finder)
{
    public async Task<IReadOnlyList<string>> ScanAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        using var advertisement = advertiser.StartAdvertising(
            WfdInformationElement.CreateSourceDeviceInformation(WfdInformationElement.DefaultRtspPort));
        var sinks = await finder.DiscoverAsync(duration, cancellationToken);
        return
        [
            .. sinks.Select(s => s.Name.Trim())
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase),
        ];
    }
}
