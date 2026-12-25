using System.Net;
using Beamly.Domain.Ports;
using Windows.Devices.Enumeration;
using Windows.Devices.WiFiDirect;

namespace Beamly.Infrastructure.WifiDirect;

/// <summary>
/// Pairs (push-button) if needed, then opens a Wi-Fi Direct link with the chosen side running the group.
/// Windows keeps that role in the pairing, so when <paramref name="pairingsFile"/> records that the pairing was
/// made with the other role, the pairing is removed and made again. Without a file, existing pairings are kept.
/// </summary>
public sealed class WinRtWifiDirectConnector(string? pairingsFile = null) : IWifiDirectConnector
{
    private readonly PairingRoleMemory? _roles = pairingsFile is null ? null : new PairingRoleMemory(pairingsFile);

    private const short GroupOwnerIntentAlways = 15;
    private const short GroupOwnerIntentNever = 0;

    public async Task<IWifiDirectLink> ConnectAsync(WfdSinkInfo sink, LinkOwner owner, CancellationToken cancellationToken)
    {
        var parameters = new WiFiDirectConnectionParameters
        {
            GroupOwnerIntent = owner == LinkOwner.ThisPc ? GroupOwnerIntentAlways : GroupOwnerIntentNever,
        };
        parameters.PreferenceOrderedConfigurationMethods.Clear();
        parameters.PreferenceOrderedConfigurationMethods.Add(WiFiDirectConfigurationMethod.PushButton);

        var info = await DeviceInformation.CreateFromIdAsync(sink.Id).AsTask(cancellationToken);
        var paired = info.Pairing.IsPaired;
        if (_roles is not null && PairingRoleMemory.MustPairAgain(paired, _roles.Recall(sink.Id), owner))
        {
            await info.Pairing.UnpairAsync().AsTask(cancellationToken);
            paired = false;
        }

        if (!paired)
        {
            await PairAsync(info, parameters, cancellationToken);
            _roles?.Remember(sink.Id, owner);
        }

        WiFiDirectDevice? device;
        try
        {
            device = await WiFiDirectDevice.FromIdAsync(sink.Id, parameters).AsTask(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new WifiDirectException($"Opening the Wi-Fi Direct link failed: {ex.Message}", ex);
        }

        if (device is null)
        {
            throw new WifiDirectException("Windows refused access to the Wi-Fi Direct device (FromIdAsync returned null).");
        }

        var pairs = device.GetConnectionEndpointPairs();
        if (pairs.Count == 0)
        {
            device.Dispose();
            throw new WifiDirectException("The Wi-Fi Direct link came up without IP endpoints.");
        }

        var pair = pairs[0];
        return new Link(device, IPAddress.Parse(pair.LocalHostName.CanonicalName), IPAddress.Parse(pair.RemoteHostName.CanonicalName));
    }

    private static async Task PairAsync(DeviceInformation info, WiFiDirectConnectionParameters parameters, CancellationToken cancellationToken)
    {
        var custom = info.Pairing.Custom;
        custom.PairingRequested += (_, args) => args.Accept();

        var result = await custom.PairAsync(
            WiFiDirectConnectionParameters.GetDevicePairingKinds(WiFiDirectConfigurationMethod.PushButton),
            DevicePairingProtectionLevel.Default,
            parameters).AsTask(cancellationToken);

        if (result.Status is not (DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired))
        {
            throw new WifiDirectException($"Wi-Fi Direct pairing failed: {result.Status}.");
        }
    }

    private sealed class Link : IWifiDirectLink
    {
        private readonly WiFiDirectDevice _device;
        private readonly TaskCompletionSource _disconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Link(WiFiDirectDevice device, IPAddress local, IPAddress remote)
        {
            _device = device;
            LocalAddress = local;
            RemoteAddress = remote;
            _device.ConnectionStatusChanged += (sender, _) =>
            {
                if (sender.ConnectionStatus == WiFiDirectConnectionStatus.Disconnected)
                {
                    _disconnected.TrySetResult();
                }
            };
        }

        public IPAddress LocalAddress { get; }

        public IPAddress RemoteAddress { get; }

        public Task Disconnected => _disconnected.Task;

        public ValueTask DisposeAsync()
        {
            _device.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
