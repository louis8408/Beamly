using System.Net;
using Beamly.Domain.Ports;

namespace Beamly.UnitTests.Fakes;

internal sealed class FakeAdvertiser : IWfdSourceAdvertiser
{
    public byte[]? AdvertisedValue { get; private set; }

    public bool Stopped { get; private set; }

    public IWfdAdvertisement StartAdvertising(byte[] wfdInformationElementValue)
    {
        AdvertisedValue = wfdInformationElementValue;
        return new Advertisement(this);
    }

    private sealed class Advertisement(FakeAdvertiser owner) : IWfdAdvertisement
    {
        public string Status => "Started";

        public void Dispose() => owner.Stopped = true;
    }
}

internal sealed class FakeFinder(params WfdSinkInfo[] sinks) : IWifiDirectSinkFinder
{
    public Task<IReadOnlyList<WfdSinkInfo>> DiscoverAsync(TimeSpan duration, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WfdSinkInfo>>(sinks);
}

internal sealed class FakeConnector(Exception? failWith = null) : IWifiDirectConnector
{
    public TaskCompletionSource LinkDrop { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public WfdSinkInfo? ConnectedTo { get; private set; }

    public LinkOwner? RequestedOwner { get; private set; }

    public bool LinkDisposed { get; private set; }

    public Task<IWifiDirectLink> ConnectAsync(WfdSinkInfo sink, LinkOwner owner, CancellationToken cancellationToken)
    {
        RequestedOwner = owner;
        if (failWith is not null)
        {
            throw failWith;
        }

        ConnectedTo = sink;
        return Task.FromResult<IWifiDirectLink>(new Link(this));
    }

    private sealed class Link(FakeConnector owner) : IWifiDirectLink
    {
        public IPAddress LocalAddress => IPAddress.Parse("192.168.137.1");

        public IPAddress RemoteAddress => IPAddress.Parse("192.168.137.247");

        public Task Disconnected => owner.LinkDrop.Task;

        public ValueTask DisposeAsync()
        {
            owner.LinkDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>Hands out <paramref name="connection"/> when accepted, or waits forever if it is null.</summary>
internal sealed class FakeListenerFactory(IRtspConnection? connection) : IRtspListenerFactory
{
    public IPEndPoint? ListenedOn { get; private set; }

    public IRtspListener Listen(IPEndPoint endPoint)
    {
        ListenedOn = endPoint;
        return new Listener(endPoint, connection);
    }

    private sealed class Listener(IPEndPoint endPoint, IRtspConnection? connection) : IRtspListener
    {
        public IPEndPoint LocalEndPoint => endPoint;

        public async Task<IRtspConnection> AcceptAsync(CancellationToken cancellationToken)
        {
            if (connection is null)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return connection!;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
