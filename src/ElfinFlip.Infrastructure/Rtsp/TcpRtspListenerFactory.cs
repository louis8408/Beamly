using System.Net;
using System.Net.Sockets;
using ElfinFlip.Domain.Ports;
using ElfinFlip.Domain.Rtsp;

namespace ElfinFlip.Infrastructure.Rtsp;

/// <summary>RTSP control channel over plain TCP, as Wi-Fi Display uses on port 7236.</summary>
public sealed class TcpRtspListenerFactory : IRtspListenerFactory
{
    public IRtspListener Listen(IPEndPoint endPoint)
    {
        var listener = new TcpListener(endPoint);
        listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        listener.Start();
        return new TcpRtspListener(listener);
    }
}

internal sealed class TcpRtspListener(TcpListener listener) : IRtspListener
{
    public IPEndPoint LocalEndPoint => (IPEndPoint)listener.LocalEndpoint;

    public async Task<IRtspConnection> AcceptAsync(CancellationToken cancellationToken)
    {
        var client = await listener.AcceptTcpClientAsync(cancellationToken);
        client.NoDelay = true;
        return new TcpRtspConnection(client);
    }

    public ValueTask DisposeAsync()
    {
        listener.Stop();
        listener.Dispose();
        return ValueTask.CompletedTask;
    }
}

internal sealed class TcpRtspConnection(TcpClient client) : IRtspConnection
{
    private readonly NetworkStream _stream = client.GetStream();
    private readonly RtspStreamParser _parser = new();
    private readonly byte[] _buffer = new byte[8192];

    public EndPoint? RemoteEndPoint => client.Client.RemoteEndPoint;

    public async Task SendAsync(RtspMessage message, CancellationToken cancellationToken)
    {
        await _stream.WriteAsync(message.ToBytes(), cancellationToken);
        await _stream.FlushAsync(cancellationToken);
    }

    public async Task<RtspMessage?> ReceiveAsync(CancellationToken cancellationToken)
    {
        RtspMessage? message;
        while (!_parser.TryRead(out message))
        {
            int read;
            try
            {
                read = await _stream.ReadAsync(_buffer, cancellationToken);
            }
            catch (IOException)
            {
                return null; // reset by peer
            }

            if (read == 0)
            {
                return null;
            }

            _parser.Append(_buffer.AsSpan(0, read));
        }

        return message;
    }

    public async ValueTask DisposeAsync()
    {
        await _stream.DisposeAsync();
        client.Dispose();
    }
}
