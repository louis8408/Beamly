using ElfinFlip.Application.Casting;
using ElfinFlip.Application.Connection;
using ElfinFlip.Application.Negotiation;
using ElfinFlip.Domain.Ports;
using ElfinFlip.Domain.Wfd;
using ElfinFlip.UnitTests.Fakes;

namespace ElfinFlip.UnitTests.Application;

public sealed class CastControllerTests
{
    private static readonly WfdSinkInfo Projector = new("wfd#1", "Bedroom Elfin Flip", IsPaired: true);

    private static readonly CastOptions Options = new(
        new SinkConnectionOptions("Bedroom Elfin Flip", TimeSpan.Zero, TimeSpan.FromSeconds(1)),
        CeaResolution.FullHd1080p30,
        BitrateKbps: 8000,
        KeepAliveInterval: TimeSpan.FromMilliseconds(50));

    private static CastController Create(IWifiDirectSinkFinder finder, FakeScreenStreamer? streamer = null, int maxAttempts = 3) =>
        new(
            new CastScreenUseCase(
                new SinkSessionOpener(new FakeAdvertiser(), finder, new FakeConnector(), new FakeListenerFactory(new FakeSinkConnection())),
                new WfdSourceNegotiator(),
                new WfdPlaybackNegotiator(teardownGrace: TimeSpan.FromMilliseconds(200)),
                streamer ?? new FakeScreenStreamer()),
            maxAttempts,
            retryDelay: TimeSpan.Zero);

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    [Fact]
    public async Task Goes_connecting_then_casting_then_back_to_idle_when_stopped()
    {
        using var controller = Create(new FakeFinder(Projector));
        var states = new List<CastState>();
        controller.StateChanged += states.Add;

        Assert.True(controller.Start(Options));
        await WaitForAsync(() => controller.State == CastState.Casting);
        var report = await controller.StopAsync();

        Assert.Equal([CastState.Connecting, CastState.Casting, CastState.Stopping, CastState.Idle], states);
        Assert.Equal(CastStage.StoppedByUser, report!.Stage);
    }

    [Fact]
    public async Task Refuses_a_second_start_while_busy()
    {
        using var controller = Create(new FakeFinder(Projector));

        Assert.True(controller.Start(Options));
        Assert.False(controller.Start(Options));
        await controller.StopAsync();
    }

    [Fact]
    public async Task Retries_when_the_projector_is_not_found_then_gives_up()
    {
        var finder = new CountingFinder();
        using var controller = Create(finder, maxAttempts: 3);
        CastReport? finished = null;
        controller.Finished += r => finished = r;

        controller.Start(Options);
        await WaitForAsync(() => finished is not null);

        Assert.Equal(3, finder.Calls);
        Assert.Equal(CastStage.SinkNotFound, finished!.Stage);
        Assert.Equal(CastState.Idle, controller.State);
    }

    [Fact]
    public async Task Succeeds_on_a_later_attempt()
    {
        var finder = new CountingFinder(appearOnCall: 2, Projector);
        using var controller = Create(finder);

        controller.Start(Options);
        await WaitForAsync(() => controller.State == CastState.Casting);
        await controller.StopAsync();

        Assert.Equal(2, finder.Calls);
    }

    [Fact]
    public async Task Returns_to_idle_and_reports_when_the_stream_fails()
    {
        using var controller = Create(new FakeFinder(Projector), new FakeScreenStreamer(crashImmediately: true));
        CastReport? finished = null;
        controller.Finished += r => finished = r;

        controller.Start(Options);
        await WaitForAsync(() => finished is not null);

        Assert.Equal(CastStage.StreamFailed, finished!.Stage);
        Assert.Equal(CastState.Idle, controller.State);
    }

    [Fact]
    public async Task Stop_when_idle_does_nothing()
    {
        using var controller = Create(new FakeFinder(Projector));
        Assert.Null(await controller.StopAsync());
    }

    private sealed class CountingFinder(int appearOnCall = int.MaxValue, params WfdSinkInfo[] sinks) : IWifiDirectSinkFinder
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<WfdSinkInfo>> DiscoverAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<WfdSinkInfo>>(Calls >= appearOnCall ? sinks : []);
        }
    }
}
