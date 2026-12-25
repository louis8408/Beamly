using System.Net;
using System.Net.Sockets;
using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

public sealed class PacedUdpRelayTests
{
    [Fact]
    public async Task Forwards_every_datagram_unchanged_and_in_order()
    {
        using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var destination = (IPEndPoint)receiver.Client.LocalEndPoint!;
        await using var relay = PacedUdpRelay.Start(destination, bitsPerSecond: 50_000_000);
        using var sender = new UdpClient();

        for (byte i = 0; i < 20; i++)
        {
            var datagram = Enumerable.Repeat(i, 1328).ToArray();
            await sender.SendAsync(datagram, relay.ListenEndPoint);
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        for (byte i = 0; i < 20; i++)
        {
            var got = await receiver.ReceiveAsync(timeout.Token);
            Assert.Equal(1328, got.Buffer.Length);
            Assert.All(got.Buffer, b => Assert.Equal(i, b));
        }
    }

    [Fact]
    public async Task Listens_only_on_this_pc()
    {
        await using var relay = PacedUdpRelay.Start(new IPEndPoint(IPAddress.Loopback, 9), bitsPerSecond: 1_000_000);

        Assert.Equal(IPAddress.Loopback, relay.ListenEndPoint.Address);
        Assert.NotEqual(0, relay.ListenEndPoint.Port);
    }

    [Fact]
    public async Task Regularly_reports_what_it_sent_and_dropped_so_the_log_shows_wifi_trouble()
    {
        using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var reports = new System.Collections.Concurrent.ConcurrentQueue<string>();
        await using var relay = PacedUdpRelay.Start(
            (IPEndPoint)receiver.Client.LocalEndPoint!, bitsPerSecond: 50_000_000, r => reports.Enqueue(r.Describe()), reportEvery: TimeSpan.FromSeconds(1));
        using var sender = new UdpClient();

        for (var i = 0; i < 20; i++)
        {
            await sender.SendAsync(new byte[1328], relay.ListenEndPoint);
        }

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!reports.Any(r => r.Contains("sent 20 packets", StringComparison.Ordinal)) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
        }

        var report = Assert.Single(reports, r => r.Contains("sent 20 packets", StringComparison.Ordinal));
        Assert.Contains("dropped 0 late", report, StringComparison.Ordinal);
        Assert.Contains("0 send errors", report, StringComparison.Ordinal);
    }
}
