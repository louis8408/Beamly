using System.Text;
using Beamly.Application.Casting;
using Beamly.Application.Connection;
using Beamly.Application.Negotiation;
using Beamly.Application.Probing;
using Beamly.Cli;
using Beamly.Infrastructure.Rtsp;
using Beamly.Infrastructure.Streaming;
using Beamly.Infrastructure.WifiDirect;

// Composition root: the only place that knows the concrete infrastructure.
CliArguments cli;
try
{
    cli = CliArguments.Parse(args);
}
catch (CliUsageException ex)
{
    Console.WriteLine(ex.Message);
    Console.WriteLine(CliArguments.Usage);
    return 2;
}

var connection = new SinkConnectionOptions(cli.SinkName, cli.Discover, cli.Wait);

using var cts = new CancellationTokenSource();
if (cli.AutoStop is { } autoStop)
{
    cts.CancelAfter(autoStop); // auto-stop, for shells without Ctrl+C
}

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var log = new StringBuilder();
var progress = new SyncProgress(line =>
{
    var stamped = $"{DateTime.Now:HH:mm:ss.fff}  {line}";
    Console.WriteLine(stamped);
    log.AppendLine(stamped);
});

var opener = new SinkSessionOpener(
    new WinRtWfdSourceAdvertiser(), new WinRtWifiDirectSinkFinder(), new WinRtWifiDirectConnector(), new TcpRtspListenerFactory());

switch (cli.Command)
{
    case "list":
        foreach (var sink in await new WinRtWifiDirectSinkFinder().DiscoverAsync(connection.DiscoveryDuration, cts.Token))
        {
            progress.Report($"{sink.Name}{(sink.IsPaired ? "  (paired)" : string.Empty)}  {sink.Id}");
        }

        return 0;

    case "probe":
        var probe = await new ProbeSinkUseCase(opener, new WfdSourceNegotiator()).RunAsync(connection, progress, cts.Token);
        progress.Report($"RESULT: {probe.Stage}{Suffix(probe.Detail)}");
        PrintTranscript(probe.Negotiation?.Transcript ?? []);
        await SaveLogAsync("probe");
        return probe.Stage == ProbeStage.Succeeded ? 0 : 1;

    case "cast":
        var streamer = new FfmpegScreenStreamer(new FfmpegStreamerOptions(
            Encoder: cli.Encoder,
            Capture: cli.Capture,
            MonitorIndex: cli.MonitorIndex,
            Diagnostics: report => progress.Report(report.Describe())));
        var cast = new CastScreenUseCase(opener, new WfdSourceNegotiator(), new WfdPlaybackNegotiator(), streamer);
        var options = new CastOptions(
            connection,
            cli.Quality.Resolution,
            cli.BitrateKbps,
            TimeSpan.FromSeconds(20),
            entry => progress.Report(TranscriptFormatter.Describe(entry) + "\n"));

        var report = await cast.RunAsync(options, progress, cts.Token);
        progress.Report(CastGuidance.ResultLine(report));
        await SaveLogAsync("cast");
        return report.Stage is CastStage.StoppedByUser or CastStage.StoppedBySink ? 0 : 1;

    default:
        Console.WriteLine(CliArguments.Usage);
        return 2;
}

void PrintTranscript(IEnumerable<TranscriptEntry> transcript)
{
    foreach (var entry in transcript)
    {
        progress.Report(TranscriptFormatter.Describe(entry) + "\n");
    }
}

async Task SaveLogAsync(string kind)
{
    var path = Path.Combine(Environment.CurrentDirectory, $"beamly-{kind}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
    await File.WriteAllTextAsync(path, log.ToString());
    Console.WriteLine($"Log saved to {path}");
}

static string Suffix(string? detail) => detail is null ? string.Empty : " - " + detail;
