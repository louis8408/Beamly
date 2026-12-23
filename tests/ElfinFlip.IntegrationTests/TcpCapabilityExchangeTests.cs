using System.Net;
using System.Net.Sockets;
using System.Text;
using ElfinFlip.Application.Negotiation;
using ElfinFlip.Infrastructure.Rtsp;
using ElfinFlip.TestFixtures;

namespace ElfinFlip.IntegrationTests;

/// <summary>
/// Runs the real negotiator over the real TCP transport against a raw socket that replays
/// the projector's captured bytes, the same way the projector connects to port 7236.
/// </summary>
public sealed class TcpCapabilityExchangeTests
{
    [Fact]
    public async Task Negotiates_with_a_replayed_projector_over_loopback_tcp()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var listener = new TcpRtspListenerFactory().Listen(new IPEndPoint(IPAddress.Loopback, 0));

        var sinkTask = RunReplayedSinkAsync(listener.LocalEndPoint, cts.Token);
        await using var connection = await listener.AcceptAsync(cts.Token);

        var result = await new WfdSourceNegotiator().RunCapabilityExchangeAsync(connection, cts.Token);
        var sawFromSource = await sinkTask;

        Assert.True(result.Succeeded, result.FailureReason);
        Assert.Equal(1010, result.Capabilities!.RtpPort);
        Assert.Contains("OPTIONS * RTSP/1.0", sawFromSource, StringComparison.Ordinal);
        Assert.Contains("GET_PARAMETER rtsp://localhost/wfd1.0 RTSP/1.0", sawFromSource, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reports_closed_when_the_sink_drops_the_socket()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var listener = new TcpRtspListenerFactory().Listen(new IPEndPoint(IPAddress.Loopback, 0));

        using var client = new TcpClient();
        await client.ConnectAsync(listener.LocalEndPoint, cts.Token);
        await using var connection = await listener.AcceptAsync(cts.Token);
        client.Close();

        var result = await new WfdSourceNegotiator().RunCapabilityExchangeAsync(connection, cts.Token);

        Assert.False(result.Succeeded);
    }

    private static async Task<string> RunReplayedSinkAsync(IPEndPoint source, CancellationToken ct)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(source, ct);
        var stream = client.GetStream();
        var seen = new StringBuilder();

        await ReadUntilAsync(stream, seen, "OPTIONS * RTSP/1.0", ct);
        await WriteAsync(stream, ProjectorCapture.SinkM1Response, ct);
        await WriteAsync(stream, ProjectorCapture.SinkM2Request, ct);
        await ReadUntilAsync(stream, seen, "wfd_client_rtp_ports", ct);
        await WriteAsync(stream, ProjectorCapture.SinkM3Response, ct);

        return seen.ToString();
    }

    private static Task WriteAsync(NetworkStream stream, string wire, CancellationToken ct) =>
        stream.WriteAsync(Encoding.Latin1.GetBytes(wire), ct).AsTask();

    private static async Task ReadUntilAsync(NetworkStream stream, StringBuilder seen, string marker, CancellationToken ct)
    {
        var buffer = new byte[4096];
        while (!seen.ToString().Contains(marker, StringComparison.Ordinal))
        {
            var read = await stream.ReadAsync(buffer, ct);
            if (read == 0)
            {
                throw new IOException("source closed the connection");
            }

            seen.Append(Encoding.Latin1.GetString(buffer, 0, read));
        }
    }
}
