using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Beamly.Infrastructure.Streaming;

/// <summary>
/// Receives ffmpeg's RTP datagrams on loopback and forwards them to the projector at an even pace.
/// A keyframe sent all at once (hundreds of packets in a few milliseconds) gets dropped by Wi-Fi, taking
/// the sound with it. ffmpeg's own pacing kills the encoder when the link stalls; this relay instead
/// drops packets that have become too old, so a stall costs a glitch, not the cast.
/// </summary>
internal sealed class PacedUdpRelay : IAsyncDisposable
{
    /// <summary>Windows wakes a sleeping thread about every 16 ms, so each burst covers 20 ms of the rate.</summary>
    private const double BurstSeconds = 0.02;
    private static readonly TimeSpan DefaultMaxDelay = TimeSpan.FromMilliseconds(250);

    private readonly Socket _inbound;
    private readonly Socket _outbound;
    private readonly IPEndPoint _destination;
    private readonly PacedSendQueue _queue;
    private readonly Lock _gate = new();
    private readonly AutoResetEvent _arrived = new(false);
    private readonly CancellationTokenSource _stop = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Thread _sender;
    private readonly Task _receiver;
    private readonly Action<string>? _report;
    private readonly TimeSpan _reportEvery;
    private TimeSpan _lastReport;
    private long _sentPackets;
    private long _sentBytes;
    private long _droppedAtLastReport;
    private int _sendErrors;
    private string? _lastSendError;

    private PacedUdpRelay(IPEndPoint destination, long bitsPerSecond, Action<string>? report, TimeSpan reportEvery, TimeSpan maxDelay)
    {
        _destination = destination;
        _report = report;
        _reportEvery = reportEvery;
        var bytesPerSecond = bitsPerSecond / 8;
        _queue = new PacedSendQueue(bytesPerSecond, (int)(bytesPerSecond * BurstSeconds), maxDelay);

        _inbound = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 8 << 20 };
        _inbound.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        ListenEndPoint = (IPEndPoint)_inbound.LocalEndPoint!;
        _outbound = new Socket(destination.AddressFamily, SocketType.Dgram, ProtocolType.Udp);

        _sender = new Thread(SendLoop) { IsBackground = true, Name = "Beamly paced sender", Priority = ThreadPriority.AboveNormal };
        _sender.Start();
        _receiver = Task.Run(ReceiveLoopAsync, CancellationToken.None);
    }

    /// <summary>Where ffmpeg should send its datagrams.</summary>
    public IPEndPoint ListenEndPoint { get; }

    public long Dropped
    {
        get
        {
            lock (_gate)
            {
                return _queue.Dropped;
            }
        }
    }

    /// <summary>
    /// Starts relaying to <paramref name="destination"/>. Every <paramref name="reportEvery"/> (default 10 s),
    /// <paramref name="report"/> gets a line saying what was sent, dropped as too late, and failed to send.
    /// Packets that waited longer than <paramref name="maxDelay"/> (default 250 ms) are dropped.
    /// </summary>
    public static PacedUdpRelay Start(
        IPEndPoint destination, long bitsPerSecond, Action<string>? report = null, TimeSpan? reportEvery = null, TimeSpan? maxDelay = null) =>
        new(destination, bitsPerSecond, report, reportEvery ?? TimeSpan.FromSeconds(10), maxDelay ?? DefaultMaxDelay);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _arrived.Set();
        _inbound.Dispose(); // ends the pending receive
        try
        {
            await _receiver;
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // expected while shutting down
        }

        _sender.Join(TimeSpan.FromSeconds(2));
        _outbound.Dispose();
        _arrived.Dispose();
        _stop.Dispose();
    }

    private async Task ReceiveLoopAsync()
    {
        var buffer = new byte[65_536];
        while (!_stop.IsCancellationRequested)
        {
            var length = await _inbound.ReceiveAsync(buffer, SocketFlags.None, _stop.Token);
            var packet = buffer.AsSpan(0, length).ToArray();
            lock (_gate)
            {
                _queue.Enqueue(packet, _clock.Elapsed);
            }

            _arrived.Set();
        }
    }

    private void SendLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            List<byte[]> due;
            int waiting;
            lock (_gate)
            {
                due = _queue.TakeDue(_clock.Elapsed);
                waiting = _queue.Count;
            }

            foreach (var packet in due)
            {
                Send(packet);
            }

            ReportIfDue();

            if (waiting > 0)
            {
                Thread.Sleep(1); // rounds up to the next timer tick
            }
            else if (due.Count == 0)
            {
                _arrived.WaitOne(TimeSpan.FromMilliseconds(100));
            }
        }
    }

    private void Send(byte[] packet)
    {
        try
        {
            _outbound.SendTo(packet, _destination);
            _sentPackets++;
            _sentBytes += packet.Length;
        }
        catch (SocketException ex)
        {
            // the link is struggling or gone; counted for the log, the Wi-Fi Direct link watcher reports real disconnects
            _sendErrors++;
            _lastSendError = ex.SocketErrorCode.ToString();
        }
        catch (ObjectDisposedException)
        {
            // shutting down
        }
    }

    private double DropPercent(long dropped) => dropped == 0 ? 0 : 100.0 * dropped / (dropped + _sentPackets);

    /// <summary>Runs on the sender thread, which owns the send counters.</summary>
    private void ReportIfDue()
    {
        var now = _clock.Elapsed;
        if (_report is null || now - _lastReport < _reportEvery)
        {
            return;
        }

        long dropped;
        TimeSpan longestWait;
        lock (_gate)
        {
            dropped = _queue.Dropped - _droppedAtLastReport;
            _droppedAtLastReport = _queue.Dropped;
            longestWait = _queue.LongestWait;
            _queue.ResetLongestWait();
        }

        var seconds = (now - _lastReport).TotalSeconds;
        var errors = _sendErrors == 0 ? "0 send errors" : $"{_sendErrors} send errors ({_lastSendError})";
        _report(string.Create(
            CultureInfo.InvariantCulture,
            $"Wi-Fi sender, last {seconds:F0} s: sent {_sentPackets} packets ({_sentBytes * 8 / seconds / 1_000_000:F1} Mbps), dropped {dropped} late ({DropPercent(dropped):F1}%), {errors}, longest wait {longestWait.TotalMilliseconds:F0} ms."));
        _lastReport = now;
        _sentPackets = 0;
        _sentBytes = 0;
        _sendErrors = 0;
    }
}
