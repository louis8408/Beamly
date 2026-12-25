using System.Net;
using Beamly.Domain.Ports;
using Beamly.Domain.Wfd;

namespace Beamly.Application.Connection;

public sealed record SinkConnectionOptions(
    string SinkName,
    TimeSpan DiscoveryDuration,
    TimeSpan SinkConnectTimeout,
    int RtspPort = WfdInformationElement.DefaultRtspPort,
    Action<WfdSinkInfo>? OnSinkFound = null,
    LinkOwner Owner = LinkOwner.Projector);

public enum SinkConnectionFailure
{
    SinkNotFound,
    WifiDirectConnectFailed,
    SinkDidNotConnect,
}

/// <summary>A sink that is linked over Wi-Fi Direct and has opened the RTSP control channel to us.</summary>
public sealed class OpenSinkSession(
    WfdSinkInfo sink,
    IWifiDirectLink link,
    IRtspConnection connection,
    IRtspListener listener,
    IWfdAdvertisement advertisement) : IAsyncDisposable
{
    public WfdSinkInfo Sink => sink;

    public IWifiDirectLink Link => link;

    public IRtspConnection Connection => connection;

    public async ValueTask DisposeAsync()
    {
        await connection.DisposeAsync();
        await link.DisposeAsync();
        await listener.DisposeAsync();
        advertisement.Dispose();
    }
}

public sealed record SinkConnectionResult(
    OpenSinkSession? Session,
    SinkConnectionFailure? Failure,
    string? Detail,
    IReadOnlyList<WfdSinkInfo> DiscoveredSinks);

/// <summary>Advertise as a source, find the named sink, link to it, and wait for it to open TCP 7236.</summary>
public sealed class SinkSessionOpener(
    IWfdSourceAdvertiser advertiser,
    IWifiDirectSinkFinder finder,
    IWifiDirectConnector connector,
    IRtspListenerFactory listenerFactory)
{
    public async Task<SinkConnectionResult> OpenAsync(
        SinkConnectionOptions options, IProgress<string> progress, CancellationToken cancellationToken)
    {
        var advertisement = advertiser.StartAdvertising(WfdInformationElement.CreateSourceDeviceInformation((ushort)options.RtspPort));
        IRtspListener? listener = null;
        IWifiDirectLink? link = null;
        try
        {
            progress.Report($"Advertising as a Miracast source ({advertisement.Status}).");
            var sinks = await DiscoverAsync(options, progress, cancellationToken);
            var sink = sinks.FirstOrDefault(s => s.Name.Contains(options.SinkName, StringComparison.OrdinalIgnoreCase));
            if (sink is null)
            {
                return Failed(SinkConnectionFailure.SinkNotFound, $"No device named like '{options.SinkName}'.", sinks);
            }

            options.OnSinkFound?.Invoke(sink);

            // Listen before linking: the sink opens the control channel within about a second of the link coming up.
            listener = listenerFactory.Listen(new IPEndPoint(IPAddress.Any, options.RtspPort));
            progress.Report($"Listening for the sink on TCP {listener.LocalEndPoint}.");

            progress.Report($"Connecting to '{sink.Name}' over Wi-Fi Direct...");
            link = await connector.ConnectAsync(sink, options.Owner, cancellationToken);
            progress.Report($"Wi-Fi Direct link up: us {link.LocalAddress}, sink {link.RemoteAddress}.");

            var connection = await AcceptAsync(listener, options.SinkConnectTimeout, cancellationToken);
            if (connection is null)
            {
                return Failed(
                    SinkConnectionFailure.SinkDidNotConnect,
                    $"The sink did not open TCP {options.RtspPort} within {options.SinkConnectTimeout.TotalSeconds:0} s.",
                    sinks);
            }

            progress.Report($"Sink connected from {connection.RemoteEndPoint}.");
            var session = new OpenSinkSession(sink, link, connection, listener, advertisement);
            (listener, link, advertisement) = (null, null, null);
            return new SinkConnectionResult(session, null, null, sinks);
        }
        catch (WifiDirectException ex)
        {
            return Failed(SinkConnectionFailure.WifiDirectConnectFailed, ex.Message, []);
        }
        finally
        {
            await DisposeIfOwnedAsync(link, listener, advertisement);
        }
    }

    private async Task<IReadOnlyList<WfdSinkInfo>> DiscoverAsync(
        SinkConnectionOptions options, IProgress<string> progress, CancellationToken cancellationToken)
    {
        progress.Report($"Looking for Wi-Fi Direct devices for {options.DiscoveryDuration.TotalSeconds:0} s...");
        var sinks = await finder.DiscoverAsync(options.DiscoveryDuration, cancellationToken);
        foreach (var s in sinks)
        {
            progress.Report($"  found: {s.Name}{(s.IsPaired ? " (paired)" : string.Empty)}");
        }

        return sinks;
    }

    private static async Task<IRtspConnection?> AcceptAsync(IRtspListener listener, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var acceptTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        acceptTimeout.CancelAfter(timeout);
        try
        {
            return await listener.AcceptAsync(acceptTimeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private static async Task DisposeIfOwnedAsync(IWifiDirectLink? link, IRtspListener? listener, IWfdAdvertisement? advertisement)
    {
        if (link is not null)
        {
            await link.DisposeAsync();
        }

        if (listener is not null)
        {
            await listener.DisposeAsync();
        }

        advertisement?.Dispose();
    }

    private static SinkConnectionResult Failed(SinkConnectionFailure failure, string detail, IReadOnlyList<WfdSinkInfo> sinks) =>
        new(null, failure, detail, sinks);
}
