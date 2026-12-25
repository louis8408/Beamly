using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

public sealed class PacedSendQueueTests
{
    private static readonly TimeSpan Ms = TimeSpan.FromMilliseconds(1);

    // 1000 bytes per second, bursts of up to 300 bytes, packets older than 500 ms are dropped
    private static PacedSendQueue Create() => new(bytesPerSecond: 1000, burstBytes: 300, maxDelay: 500 * Ms);

    private static byte[] Packet(int size = 100) => new byte[size];

    [Fact]
    public void Sends_a_burst_straight_away_then_holds_the_rest()
    {
        var queue = Create();
        for (var i = 0; i < 5; i++)
        {
            queue.Enqueue(Packet(), TimeSpan.Zero);
        }

        Assert.Equal(3, queue.TakeDue(TimeSpan.Zero).Count);
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void Releases_held_packets_at_the_configured_rate()
    {
        var queue = Create();
        for (var i = 0; i < 6; i++)
        {
            queue.Enqueue(Packet(), TimeSpan.Zero);
        }

        queue.TakeDue(TimeSpan.Zero);

        Assert.Single(queue.TakeDue(100 * Ms));  // 100 ms at 1000 B/s = one 100-byte packet
        Assert.Equal(2, queue.TakeDue(300 * Ms).Count);
    }

    [Fact]
    public void Does_not_save_up_more_than_one_burst_while_idle()
    {
        var queue = Create();
        queue.TakeDue(TimeSpan.Zero);
        for (var i = 0; i < 10; i++)
        {
            queue.Enqueue(Packet(), 10_000 * Ms);
        }

        Assert.Equal(3, queue.TakeDue(10_000 * Ms).Count);
    }

    [Fact]
    public void Drops_packets_that_waited_too_long_instead_of_sending_them_late()
    {
        var queue = Create();
        for (var i = 0; i < 10; i++)
        {
            queue.Enqueue(Packet(), TimeSpan.Zero);
        }

        queue.TakeDue(TimeSpan.Zero);          // 3 sent, 7 waiting
        queue.Enqueue(Packet(), 550 * Ms);      // a fresh one after a stall

        var sent = queue.TakeDue(600 * Ms);

        Assert.Single(sent);
        Assert.Equal(7, queue.Dropped);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Sends_a_packet_bigger_than_a_burst_rather_than_holding_it_forever()
    {
        var queue = Create();
        queue.Enqueue(Packet(1328), TimeSpan.Zero);

        Assert.Single(queue.TakeDue(TimeSpan.Zero));
    }

    [Fact]
    public void Remembers_how_long_the_slowest_sent_packet_waited_until_reset()
    {
        var queue = Create();
        for (var i = 0; i < 5; i++)
        {
            queue.Enqueue(Packet(), TimeSpan.Zero);
        }

        queue.TakeDue(TimeSpan.Zero);
        queue.TakeDue(200 * Ms);

        Assert.Equal(200 * Ms, queue.LongestWait);
        queue.ResetLongestWait();
        Assert.Equal(TimeSpan.Zero, queue.LongestWait);
    }
}
