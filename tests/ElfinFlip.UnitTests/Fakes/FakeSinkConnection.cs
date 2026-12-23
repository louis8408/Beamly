using System.Net;
using System.Text;
using System.Threading.Channels;
using ElfinFlip.Domain.Ports;
using ElfinFlip.Domain.Rtsp;
using ElfinFlip.TestFixtures;

namespace ElfinFlip.UnitTests.Fakes;

/// <summary>An in-memory sink. By default it behaves like the real projector (see <see cref="ProjectorScript"/>).</summary>
internal sealed class FakeSinkConnection : IRtspConnection
{
    private readonly Channel<RtspMessage?> _toSource = Channel.CreateUnbounded<RtspMessage?>();
    private readonly Func<RtspMessage, IEnumerable<RtspMessage?>> _behaviour;
    private readonly Lock _gate = new();

    public FakeSinkConnection(Func<RtspMessage, IEnumerable<RtspMessage?>>? behaviour = null) =>
        _behaviour = behaviour ?? new ProjectorScript().Respond;

    public List<RtspMessage> Received { get; } = [];

    public EndPoint? RemoteEndPoint => new IPEndPoint(IPAddress.Parse("192.168.137.247"), 51036);

    public static RtspMessage Parse(string wire)
    {
        var parser = new RtspStreamParser();
        parser.Append(Encoding.Latin1.GetBytes(wire));
        return parser.TryRead(out var message) ? message! : throw new InvalidOperationException("bad fixture");
    }

    /// <summary>Lets a test push a message the sink sends on its own initiative.</summary>
    public void SinkSends(RtspMessage message) => _toSource.Writer.TryWrite(message);

    public Task SendAsync(RtspMessage message, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            Received.Add(message);
            foreach (var reply in _behaviour(message))
            {
                _toSource.Writer.TryWrite(reply);
            }
        }

        return Task.CompletedTask;
    }

    public async Task<RtspMessage?> ReceiveAsync(CancellationToken cancellationToken) =>
        await _toSource.Reader.ReadAsync(cancellationToken);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>
/// Replays the projector for M1–M3 from the capture, then follows the Wi-Fi Display spec for M4–M8
/// (the projector has not been observed past M3 yet).
/// </summary>
internal sealed class ProjectorScript
{
    public const string StreamUri = "rtsp://192.168.137.1/wfd1.0/streamid=0";
    private int _sinkCSeq = 2; // the capture's M2 used CSeq 2

    public IEnumerable<RtspMessage?> Respond(RtspMessage fromSource)
    {
        if (fromSource.IsResponse)
        {
            // Our answer to the sink's SETUP carries Transport; the sink then sends PLAY (M7).
            return fromSource.GetHeader("Transport") is null
                ? []
                : [SinkRequest("PLAY", StreamUri, [new("Session", SessionOf(fromSource))])];
        }

        var ok = RtspMessage.Response(200, "OK", fromSource.CSeq!.Value);
        return fromSource switch
        {
            { Method: "OPTIONS" } => [FakeSinkConnection.Parse(ProjectorCapture.SinkM1Response), FakeSinkConnection.Parse(ProjectorCapture.SinkM2Request)],
            { Method: "GET_PARAMETER", Body.Length: > 0 } => [FakeSinkConnection.Parse(ProjectorCapture.SinkM3Response)],
            { Method: "GET_PARAMETER" } => [ok], // M16 keep-alive
            { Method: "SET_PARAMETER" } when fromSource.Body.Contains("wfd_trigger_method: SETUP", StringComparison.Ordinal) =>
                [ok, SinkRequest("SETUP", StreamUri, [new("Transport", "RTP/AVP/UDP;unicast;client_port=1010")])],
            { Method: "SET_PARAMETER" } when fromSource.Body.Contains("wfd_trigger_method: TEARDOWN", StringComparison.Ordinal) =>
                [ok, SinkRequest("TEARDOWN", StreamUri, [])],
            _ => [ok],
        };
    }

    private static string SessionOf(RtspMessage message) => message.GetHeader("Session")!.Split(';')[0];

    private RtspMessage SinkRequest(string method, string uri, IEnumerable<KeyValuePair<string, string>> headers) =>
        RtspMessage.Request(method, uri, ++_sinkCSeq, headers);
}
