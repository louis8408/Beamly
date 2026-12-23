using ElfinFlip.Application.Connection;
using ElfinFlip.Application.Negotiation;
using ElfinFlip.Application.Probing;
using ElfinFlip.Domain.Ports;
using ElfinFlip.Domain.Wfd;
using ElfinFlip.UnitTests.Fakes;

namespace ElfinFlip.UnitTests.Application;

public sealed class ProbeSinkUseCaseTests
{
    private static readonly WfdSinkInfo Projector = new("wfd#1", "Bedroom Elfin Flip", IsPaired: true);
    private static readonly WfdSinkInfo Neighbour = new("wfd#2", "Living Room TV", IsPaired: false);
    private static readonly SinkConnectionOptions Options = new("Bedroom Elfin Flip", TimeSpan.Zero, TimeSpan.FromMilliseconds(300));

    private static ProbeSinkUseCase Create(
        FakeAdvertiser advertiser,
        IWifiDirectSinkFinder finder,
        IWifiDirectConnector connector,
        IRtspListenerFactory listeners) =>
        new(new SinkSessionOpener(advertiser, finder, connector, listeners), new WfdSourceNegotiator());

    [Fact]
    public async Task Succeeds_end_to_end_and_cleans_up()
    {
        var advertiser = new FakeAdvertiser();
        var connector = new FakeConnector();
        var listeners = new FakeListenerFactory(new FakeSinkConnection());

        var report = await Create(advertiser, new FakeFinder(Neighbour, Projector), connector, listeners)
            .RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(ProbeStage.Succeeded, report.Stage);
        Assert.Same(Projector, connector.ConnectedTo);
        Assert.Equal(7236, listeners.ListenedOn!.Port);
        Assert.Equal(WfdInformationElement.CreateSourceDeviceInformation(), advertiser.AdvertisedValue);
        Assert.True(connector.LinkDisposed);
        Assert.True(advertiser.Stopped);
    }

    [Fact]
    public async Task Matches_the_sink_name_case_insensitively()
    {
        var connector = new FakeConnector();
        var options = Options with { SinkName = "bedroom elfin" };

        await Create(new FakeAdvertiser(), new FakeFinder(Projector), connector, new FakeListenerFactory(new FakeSinkConnection()))
            .RunAsync(options, new Progress<string>(), CancellationToken.None);

        Assert.Same(Projector, connector.ConnectedTo);
    }

    [Fact]
    public async Task Reports_sink_not_found_with_what_was_seen()
    {
        var report = await Create(new FakeAdvertiser(), new FakeFinder(Neighbour), new FakeConnector(), new FakeListenerFactory(null))
            .RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(ProbeStage.SinkNotFound, report.Stage);
        Assert.Equal([Neighbour], report.DiscoveredSinks);
    }

    [Fact]
    public async Task Reports_a_failed_wifi_direct_connection()
    {
        var connector = new FakeConnector(new WifiDirectException("pairing refused"));

        var report = await Create(new FakeAdvertiser(), new FakeFinder(Projector), connector, new FakeListenerFactory(null))
            .RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(ProbeStage.WifiDirectConnectFailed, report.Stage);
        Assert.Contains("pairing refused", report.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reports_when_the_sink_never_opens_the_control_channel()
    {
        var connector = new FakeConnector();

        var report = await Create(new FakeAdvertiser(), new FakeFinder(Projector), connector, new FakeListenerFactory(null))
            .RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(ProbeStage.SinkDidNotConnect, report.Stage);
        Assert.True(connector.LinkDisposed);
    }
}
