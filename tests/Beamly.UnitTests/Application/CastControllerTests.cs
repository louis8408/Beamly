using Beamly.Application.Casting;
using Beamly.Application.Connection;
using Beamly.Application.Negotiation;
using Beamly.Domain.Ports;
using Beamly.Domain.Wfd;
using Beamly.UnitTests.Fakes;

namespace Beamly.UnitTests.Application;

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
    public async Task Reports_each_step_with_the_attempt_number()
    {
        var finder = new CountingFinder(appearOnCall: 2, Projector);
        using var controller = Create(finder);
        var steps = new List<CastProgress>();
        controller.Progressed += p => { lock (steps) { steps.Add(p); } };

        controller.Start(Options);
        await WaitForAsync(() => controller.State == CastState.Casting);
        await controller.StopAsync();

        Assert.Equal(
            [
                new CastProgress(CastStep.Searching, 1, 3),
                new CastProgress(CastStep.Searching, 2, 3),
                new CastProgress(CastStep.Connecting, 2, 3),
                new CastProgress(CastStep.Negotiating, 2, 3),
                new CastProgress(CastStep.Streaming, 2, 3),
            ],
            steps);
    }

    [Fact]
    public async Task Stopping_while_waiting_to_retry_reports_stopped_by_user_not_the_earlier_failure()
    {
        var finder = new CountingFinder();
        using var controller = new CastController(
            new CastScreenUseCase(
                new SinkSessionOpener(new FakeAdvertiser(), finder, new FakeConnector(), new FakeListenerFactory(new FakeSinkConnection())),
                new WfdSourceNegotiator(),
                new WfdPlaybackNegotiator(),
                new FakeScreenStreamer()),
            maxAttempts: 3,
            retryDelay: TimeSpan.FromSeconds(30));

        controller.Start(Options);
        await WaitForAsync(() => finder.Calls == 1);
        await Task.Delay(50);
        var report = await controller.StopAsync();

        Assert.Equal(CastStage.StoppedByUser, report!.Stage);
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
