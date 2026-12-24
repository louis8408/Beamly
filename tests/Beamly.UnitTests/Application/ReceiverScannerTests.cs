using Beamly.Application.Connection;
using Beamly.Domain.Ports;
using Beamly.UnitTests.Fakes;

namespace Beamly.UnitTests.Application;

public sealed class ReceiverScannerTests
{
    [Fact]
    public async Task Returns_receiver_names_sorted_without_duplicates_or_blanks()
    {
        var finder = new FakeFinder(
            new WfdSinkInfo("1", "Living Room TV", false),
            new WfdSinkInfo("2", "bedroom Elfin Flip", true),
            new WfdSinkInfo("3", "  ", false),
            new WfdSinkInfo("4", "Living Room TV", false));

        var names = await new ReceiverScanner(new FakeAdvertiser(), finder).ScanAsync(TimeSpan.Zero, CancellationToken.None);

        Assert.Equal(["bedroom Elfin Flip", "Living Room TV"], names);
    }

    [Fact]
    public async Task Advertises_as_a_source_while_scanning_and_stops_afterwards()
    {
        var advertiser = new FakeAdvertiser();

        await new ReceiverScanner(advertiser, new FakeFinder()).ScanAsync(TimeSpan.Zero, CancellationToken.None);

        Assert.NotNull(advertiser.AdvertisedValue);
        Assert.True(advertiser.Stopped);
    }
}
