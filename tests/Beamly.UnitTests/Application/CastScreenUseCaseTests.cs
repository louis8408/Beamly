using System.Net;
using Beamly.Application.Casting;
using Beamly.Application.Connection;
using Beamly.Application.Negotiation;
using Beamly.Domain.Ports;
using Beamly.Domain.Wfd;
using Beamly.UnitTests.Fakes;

namespace Beamly.UnitTests.Application;

public sealed class CastScreenUseCaseTests
{
    private static readonly WfdSinkInfo Projector = new("wfd#1", "Bedroom Elfin Flip", IsPaired: true);

    private static readonly CastOptions Options = new(
        new SinkConnectionOptions("Bedroom Elfin Flip", TimeSpan.Zero, TimeSpan.FromSeconds(1)),
        CeaResolution.FullHd1080p30,
        BitrateKbps: 8000,
        KeepAliveInterval: TimeSpan.FromMilliseconds(50));

    private static CastScreenUseCase Create(FakeConnector connector, FakeScreenStreamer streamer) =>
        new(
            new SinkSessionOpener(new FakeAdvertiser(), new FakeFinder(Projector), connector, new FakeListenerFactory(new FakeSinkConnection())),
            new WfdSourceNegotiator(),
            new WfdPlaybackNegotiator(),
            streamer);

    [Fact]
    public async Task Streams_to_the_sinks_RTP_port_until_the_user_stops()
    {
        var streamer = new FakeScreenStreamer();
        var connector = new FakeConnector();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));

        var report = await Create(connector, streamer).RunAsync(Options, new Progress<string>(), stop.Token);

        Assert.Equal(CastStage.StoppedByUser, report.Stage);
        Assert.Equal(IPAddress.Parse("192.168.137.247"), streamer.Started!.Destination);
        Assert.Equal(1010, streamer.Started.RtpPort);
        Assert.Equal(CeaResolution.FullHd1080p30, streamer.Started.Format.Resolution);
        Assert.Equal(8000, streamer.Started.BitrateKbps);
        Assert.True(streamer.Stopped);
        Assert.True(connector.LinkDisposed);
        Assert.Contains(report.Transcript, t => t.Message.Method == "PLAY");
    }

    [Fact]
    public async Task Hands_the_users_tuning_to_the_streamer()
    {
        var streamer = new FakeScreenStreamer();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var tuning = new StreamTuning(KeyframeBufferMs: 80, KeyframeIntervalSeconds: 2, PaceMultiplier: 3, MaxDelayMs: 400);

        await Create(new FakeConnector(), streamer).RunAsync(Options with { Tuning = tuning }, new Progress<string>(), stop.Token);

        Assert.Equal(tuning, streamer.Started!.Tuning);
    }

    [Fact]
    public async Task Uses_the_default_tuning_when_none_is_given()
    {
        var streamer = new FakeScreenStreamer();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Create(new FakeConnector(), streamer).RunAsync(Options, new Progress<string>(), stop.Token);

        Assert.Equal(new StreamTuning(), streamer.Started!.Tuning);
    }

    [Fact]
    public async Task Lets_the_projector_run_the_wifi_direct_connection_by_default()
    {
        var connector = new FakeConnector();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Create(connector, new FakeScreenStreamer()).RunAsync(Options, new Progress<string>(), stop.Token);

        Assert.Equal(LinkOwner.Projector, connector.RequestedOwner);
    }

    [Fact]
    public async Task Lets_this_pc_run_the_connection_when_chosen()
    {
        var connector = new FakeConnector();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var options = Options with { Connection = Options.Connection with { Owner = LinkOwner.ThisPc } };

        await Create(connector, new FakeScreenStreamer()).RunAsync(options, new Progress<string>(), stop.Token);

        Assert.Equal(LinkOwner.ThisPc, connector.RequestedOwner);
    }

    [Fact]
    public async Task When_the_projector_is_missing_reports_the_receivers_it_did_see()
    {
        var useCase = new CastScreenUseCase(
            new SinkSessionOpener(
                new FakeAdvertiser(),
                new FakeFinder(new WfdSinkInfo("wfd#2", "75\" Crystal UHD", false), new WfdSinkInfo("wfd#3", "Living Room TV", false)),
                new FakeConnector(),
                new FakeListenerFactory(new FakeSinkConnection())),
            new WfdSourceNegotiator(),
            new WfdPlaybackNegotiator(),
            new FakeScreenStreamer());

        var report = await useCase.RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(CastStage.SinkNotFound, report.Stage);
        Assert.Equal(["75\" Crystal UHD", "Living Room TV"], report.FoundReceivers);
    }

    [Fact]
    public async Task Stops_and_reports_when_the_wifi_direct_link_drops()
    {
        var streamer = new FakeScreenStreamer();
        var connector = new FakeConnector();
        _ = Task.Delay(300).ContinueWith(_ => connector.LinkDrop.TrySetResult(), TaskScheduler.Default);

        var report = await Create(connector, streamer).RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(CastStage.LinkLost, report.Stage);
        Assert.True(streamer.Stopped);
    }

    [Fact]
    public async Task Reports_every_message_live_as_it_happens()
    {
        var seen = new List<TranscriptEntry>();
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var report = await Create(new FakeConnector(), new FakeScreenStreamer())
            .RunAsync(Options with { OnMessage = seen.Add }, new Progress<string>(), stop.Token);

        Assert.Equal(report.Transcript.Count, seen.Count);
    }

    [Fact]
    public async Task Reports_when_the_encoder_stops_by_itself()
    {
        var streamer = new FakeScreenStreamer(crashImmediately: true);

        var report = await Create(new FakeConnector(), streamer).RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(CastStage.StreamFailed, report.Stage);
        Assert.True(streamer.Stopped);
    }

    [Fact]
    public async Task Does_not_start_streaming_when_the_sink_is_missing()
    {
        var streamer = new FakeScreenStreamer();
        var useCase = new CastScreenUseCase(
            new SinkSessionOpener(new FakeAdvertiser(), new FakeFinder(), new FakeConnector(), new FakeListenerFactory(null)),
            new WfdSourceNegotiator(),
            new WfdPlaybackNegotiator(),
            streamer);

        var report = await useCase.RunAsync(Options, new Progress<string>(), CancellationToken.None);

        Assert.Equal(CastStage.SinkNotFound, report.Stage);
        Assert.Null(streamer.Started);
    }
}
