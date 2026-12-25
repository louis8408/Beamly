using Beamly.Application.Diagnostics;
using Beamly.Domain.Ports;

namespace Beamly.UnitTests.Diagnostics;

public sealed class StreamHealthTests
{
    private static WifiSendReport Sent(long packets, long dropped, int errors = 0) => new(10, packets, 8.4, dropped, errors, null, 50);

    [Theory]
    [InlineData(8000, 0, "Good")]
    [InlineData(8000, 30, "Good")]          // 0.4%: a blip
    [InlineData(8000, 200, "Some packets dropped")]
    [InlineData(8000, 1000, "Poor")]        // 11%
    [InlineData(100, 10_000, "Poor")]       // the link has all but stopped
    public void Rates_the_connection_by_the_share_of_packets_dropped(long packets, long dropped, string expected) =>
        Assert.Equal(expected, StreamHealth.Rate(Sent(packets, dropped)).Label);

    [Fact]
    public void Send_errors_are_never_good() =>
        Assert.NotEqual("Good", StreamHealth.Rate(Sent(8000, 0, errors: 5)).Label);

    [Fact]
    public void Gives_advice_when_the_connection_is_poor() =>
        Assert.Contains("back of the PC", StreamHealth.Rate(Sent(100, 10_000)).Advice, StringComparison.Ordinal);
}
