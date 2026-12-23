using System.Net;
using Beamly.Domain.Rtsp;

namespace Beamly.Domain.Ports;

/// <summary>An RTSP control connection with a sink.</summary>
public interface IRtspConnection : IAsyncDisposable
{
    EndPoint? RemoteEndPoint { get; }

    Task SendAsync(RtspMessage message, CancellationToken cancellationToken);

    /// <summary>Returns the next message, or <c>null</c> when the peer closed the connection.</summary>
    Task<RtspMessage?> ReceiveAsync(CancellationToken cancellationToken);
}

public interface IRtspListener : IAsyncDisposable
{
    IPEndPoint LocalEndPoint { get; }

    Task<IRtspConnection> AcceptAsync(CancellationToken cancellationToken);
}

public interface IRtspListenerFactory
{
    IRtspListener Listen(IPEndPoint endPoint);
}
