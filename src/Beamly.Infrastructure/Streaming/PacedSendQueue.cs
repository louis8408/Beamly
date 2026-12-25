namespace Beamly.Infrastructure.Streaming;

/// <summary>
/// A token-bucket send queue: releases packets at <paramref name="bytesPerSecond"/> with bursts of at most
/// <paramref name="burstBytes"/>, and drops packets that have waited longer than <paramref name="maxDelay"/>.
/// Not thread-safe; times are measured from any fixed start.
/// </summary>
internal sealed class PacedSendQueue(long bytesPerSecond, int burstBytes, TimeSpan maxDelay)
{
    private readonly Queue<(byte[] Data, TimeSpan Arrived)> _waiting = new();
    private double _tokens = burstBytes;
    private TimeSpan _lastRefill;

    public int Count => _waiting.Count;

    /// <summary>Packets thrown away because they would have arrived too late to be useful.</summary>
    public long Dropped { get; private set; }

    /// <summary>How long the slowest packet sent since the last <see cref="ResetLongestWait"/> waited here.</summary>
    public TimeSpan LongestWait { get; private set; }

    public void ResetLongestWait() => LongestWait = TimeSpan.Zero;

    public void Enqueue(byte[] packet, TimeSpan now) => _waiting.Enqueue((packet, now));

    public List<byte[]> TakeDue(TimeSpan now)
    {
        if (now > _lastRefill)
        {
            _tokens = Math.Min(burstBytes, _tokens + ((now - _lastRefill).TotalSeconds * bytesPerSecond));
            _lastRefill = now;
        }

        var due = new List<byte[]>();
        while (_waiting.TryPeek(out var head))
        {
            if (now - head.Arrived > maxDelay)
            {
                _waiting.Dequeue();
                Dropped++;
                continue;
            }

            // a packet larger than a whole burst goes out once the bucket is full, leaving it in debt
            if (_tokens < Math.Min(head.Data.Length, burstBytes))
            {
                break;
            }

            _tokens -= head.Data.Length;
            if (now - head.Arrived > LongestWait)
            {
                LongestWait = now - head.Arrived;
            }

            due.Add(_waiting.Dequeue().Data);
        }

        return due;
    }
}
