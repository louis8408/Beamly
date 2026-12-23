using System.Net;

namespace ElfinFlip.Domain.Ports;

/// <summary>A Wi-Fi Direct peer that may be a Miracast sink.</summary>
public sealed record WfdSinkInfo(string Id, string Name, bool IsPaired);

/// <summary>An active advertisement of this PC as a Wi-Fi Display source.</summary>
public interface IWfdAdvertisement : IDisposable
{
    string Status { get; }
}

public interface IWfdSourceAdvertiser
{
    IWfdAdvertisement StartAdvertising(byte[] wfdInformationElementValue);
}

public interface IWifiDirectSinkFinder
{
    Task<IReadOnlyList<WfdSinkInfo>> DiscoverAsync(TimeSpan duration, CancellationToken cancellationToken);
}

/// <summary>An established Wi-Fi Direct link; disposing it tears the link down.</summary>
public interface IWifiDirectLink : IAsyncDisposable
{
    IPAddress LocalAddress { get; }

    IPAddress RemoteAddress { get; }

    /// <summary>Completes when the operating system reports the link as disconnected.</summary>
    Task Disconnected { get; }
}

public interface IWifiDirectConnector
{
    Task<IWifiDirectLink> ConnectAsync(WfdSinkInfo sink, CancellationToken cancellationToken);
}

public sealed class WifiDirectException : Exception
{
    public WifiDirectException()
    {
    }

    public WifiDirectException(string message)
        : base(message)
    {
    }

    public WifiDirectException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
