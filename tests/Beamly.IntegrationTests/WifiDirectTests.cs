using Beamly.Domain.Ports;
using Beamly.Domain.Wfd;
using Beamly.Infrastructure.WifiDirect;

namespace Beamly.IntegrationTests;

/// <summary>
/// Runs only when BEAMLY_TEST_SINK names a receiver that is switched on and showing its Miracast screen,
/// e.g. <c>$env:BEAMLY_TEST_SINK = "Bedroom Elfin Flip"</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class HardwareFactAttribute : FactAttribute
{
    public HardwareFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BEAMLY_TEST_SINK")))
        {
            Skip = "Set BEAMLY_TEST_SINK to a receiver's name to run this test against real hardware.";
        }
    }
}

/// <summary>Needs a Wi-Fi adapter with Wi-Fi Direct (not available on CI runners).</summary>
[Trait("Category", "Desktop")]
public sealed class WifiDirectTests
{
    [Fact]
    public async Task Advertises_as_a_miracast_source_and_stops_cleanly()
    {
        var advertisement = new WinRtWfdSourceAdvertiser().StartAdvertising(WfdInformationElement.CreateSourceDeviceInformation());
        await Task.Delay(500);

        // Windows reports Started or Aborted here (Aborted still lets receivers connect; see the README); never Created.
        Assert.DoesNotContain("Created", advertisement.Status, StringComparison.Ordinal);

        advertisement.Dispose();
        advertisement.Dispose(); // safe to repeat
    }

    [Fact]
    public async Task Discovers_nearby_receivers_for_the_requested_time()
    {
        var started = DateTime.UtcNow;

        var sinks = await new WinRtWifiDirectSinkFinder().DiscoverAsync(TimeSpan.FromSeconds(3), CancellationToken.None);

        Assert.InRange(DateTime.UtcNow - started, TimeSpan.FromSeconds(2.5), TimeSpan.FromSeconds(15));
        Assert.All(sinks, sink =>
        {
            Assert.False(string.IsNullOrWhiteSpace(sink.Id));
            Assert.NotNull(sink.Name);
        });
    }

    [Fact]
    public async Task Discovery_stops_early_when_cancelled()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var started = DateTime.UtcNow;

        try
        {
            await new WinRtWifiDirectSinkFinder().DiscoverAsync(TimeSpan.FromSeconds(30), cancel.Token);
        }
        catch (OperationCanceledException)
        {
            // either returning early or throwing is a valid way to honour cancellation
        }

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10), "discovery ignored cancellation");
    }

    [HardwareFact]
    public async Task Connects_to_the_test_receiver_and_reports_both_addresses()
    {
        var name = Environment.GetEnvironmentVariable("BEAMLY_TEST_SINK")!;
        using var advertisement = new WinRtWfdSourceAdvertiser().StartAdvertising(WfdInformationElement.CreateSourceDeviceInformation());
        var sinks = await new WinRtWifiDirectSinkFinder().DiscoverAsync(TimeSpan.FromSeconds(15), CancellationToken.None);
        var sink = sinks.FirstOrDefault(s => s.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        Assert.True(sink is not null, $"'{name}' was not found. Found: {string.Join(", ", sinks.Select(s => s.Name))}");

        await using IWifiDirectLink link = await new WinRtWifiDirectConnector().ConnectAsync(sink, LinkOwner.Projector, CancellationToken.None);

        Assert.NotEqual(link.LocalAddress, link.RemoteAddress);
        Assert.False(link.Disconnected.IsCompleted);
    }
}
