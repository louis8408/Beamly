using ElfinFlip.Domain.Ports;
using ElfinFlip.Domain.Wfd;
using Windows.Devices.WiFiDirect;
using Windows.Security.Cryptography;

namespace ElfinFlip.Infrastructure.WifiDirect;

/// <summary>Publishes a Wi-Fi Direct advertisement carrying the Wi-Fi Display (Miracast source) IE.</summary>
public sealed class WinRtWfdSourceAdvertiser : IWfdSourceAdvertiser
{
    public IWfdAdvertisement StartAdvertising(byte[] wfdInformationElementValue)
    {
        var publisher = new WiFiDirectAdvertisementPublisher();
        var ie = new WiFiDirectInformationElement
        {
            Oui = CryptographicBuffer.CreateFromByteArray(WfdInformationElement.WfaOui()),
            OuiType = WfdInformationElement.OuiType,
            Value = CryptographicBuffer.CreateFromByteArray(wfdInformationElementValue),
        };

        publisher.Advertisement.InformationElements.Add(ie);
        publisher.Advertisement.ListenStateDiscoverability = WiFiDirectAdvertisementListenStateDiscoverability.Normal;
        publisher.Advertisement.IsAutonomousGroupOwnerEnabled = false;

        var advertisement = new Advertisement(publisher);
        publisher.Start();
        return advertisement;
    }

    private sealed class Advertisement : IWfdAdvertisement
    {
        private readonly WiFiDirectAdvertisementPublisher _publisher;
        private string? _lastError;

        public Advertisement(WiFiDirectAdvertisementPublisher publisher)
        {
            _publisher = publisher;
            _publisher.StatusChanged += (_, args) =>
            {
                if (args.Error != WiFiDirectError.Success)
                {
                    _lastError = args.Error.ToString();
                }
            };
        }

        public string Status => _lastError is null ? _publisher.Status.ToString() : $"{_publisher.Status} ({_lastError})";

        public void Dispose()
        {
            if (_publisher.Status == WiFiDirectAdvertisementPublisherStatus.Started)
            {
                _publisher.Stop();
            }
        }
    }
}
