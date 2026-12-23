using System.Globalization;
using System.Text;
using ElfinFlip.Application.Casting;
using ElfinFlip.Application.Connection;
using ElfinFlip.Application.Negotiation;
using ElfinFlip.Application.Probing;
using ElfinFlip.Cli;
using ElfinFlip.Domain.Wfd;
using ElfinFlip.Infrastructure.Rtsp;
using ElfinFlip.Infrastructure.Streaming;
using ElfinFlip.Infrastructure.WifiDirect;

// Composition root: the only place that knows the concrete infrastructure.
var command = args.FirstOrDefault() ?? "cast";
var connection = new SinkConnectionOptions(
    Option(args, "--name") ?? "Bedroom Elfin Flip",
    TimeSpan.FromSeconds(Number(args, "--discover", 10)),
    TimeSpan.FromSeconds(Number(args, "--wait", 20)));

using var cts = new CancellationTokenSource();
if (Option(args, "--seconds") is not null)
{
    cts.CancelAfter(TimeSpan.FromSeconds(Number(args, "--seconds", 60))); // auto-stop, for shells without Ctrl+C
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

switch (command)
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
            Encoder: Option(args, "--encoder") == "x264" ? VideoEncoder.X264 : VideoEncoder.Nvenc,
            Capture: Option(args, "--capture") == "gdigrab" ? CaptureMethod.Gdigrab : CaptureMethod.Ddagrab,
            MonitorIndex: (int)Number(args, "--monitor", 0)));
        var cast = new CastScreenUseCase(opener, new WfdSourceNegotiator(), new WfdPlaybackNegotiator(), streamer);
        var options = new CastOptions(
            connection,
            Resolution(Option(args, "--res")),
            (int)Number(args, "--bitrate", 8000),
            TimeSpan.FromSeconds(20),
            entry => progress.Report(Describe(entry)));

        var report = await cast.RunAsync(options, progress, cts.Token);
        progress.Report($"RESULT: {report.Stage}{Suffix(report.Detail)}");
        await SaveLogAsync("cast");
        return report.Stage is CastStage.StoppedByUser or CastStage.StoppedBySink ? 0 : 1;

    default:
        Console.WriteLine("""
            usage: ElfinFlip.Cli [cast|probe|list] [options]
              --name "Bedroom Elfin Flip"   sink to connect to (substring match)
              --discover 10 --wait 20       seconds to scan / to wait for the sink
              --res 1080p30|1080p60|720p60|720p30
              --bitrate 8000                kbps
              --encoder nvenc|x264  --capture ddagrab|gdigrab  --monitor 0
              --seconds 60                  stop by itself after this long
            """);
        return 2;
}

void PrintTranscript(IEnumerable<TranscriptEntry> transcript)
{
    foreach (var entry in transcript)
    {
        progress.Report(Describe(entry));
    }
}

static string Describe(TranscriptEntry entry)
{
    var arrow = entry.Direction == MessageDirection.SourceToSink ? ">>> PC -> projector" : "<<< projector -> PC";
    return $"{arrow}\n{entry.Message.Serialize().TrimEnd()}\n";
}

async Task SaveLogAsync(string kind)
{
    var path = Path.Combine(Environment.CurrentDirectory, $"elfinflip-{kind}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
    await File.WriteAllTextAsync(path, log.ToString());
    Console.WriteLine($"Log saved to {path}");
}

static string Suffix(string? detail) => detail is null ? string.Empty : " - " + detail;

static string? Option(string[] args, string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static double Number(string[] args, string name, double fallback) =>
    Option(args, name) is { } v ? double.Parse(v, CultureInfo.InvariantCulture) : fallback;

static CeaResolution Resolution(string? value) => value switch
{
    "720p30" => CeaResolution.Hd720p30,
    "720p60" => CeaResolution.Hd720p60,
    "1080p60" => CeaResolution.FullHd1080p60,
    _ => CeaResolution.FullHd1080p30,
};
