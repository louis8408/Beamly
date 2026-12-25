using System.Diagnostics;
using System.Globalization;
using System.Net;
using Beamly.Domain.Ports;

namespace Beamly.Infrastructure.Streaming;

public enum VideoEncoder
{
    /// <summary>NVIDIA hardware encoder.</summary>
    Nvenc,

    /// <summary>Software encoder; works everywhere, uses more CPU.</summary>
    X264,
}

public enum CaptureMethod
{
    /// <summary>Desktop Duplication (GPU side, what Windows' own Miracast uses).</summary>
    Ddagrab,

    /// <summary>GDI screen grab; slower, but works on any setup.</summary>
    Gdigrab,
}

/// <param name="Diagnostics">Gets reports every 10 s while casting: what reached the Wi-Fi, what was dropped, and the sound capture.</param>
public sealed record FfmpegStreamerOptions(
    string? FfmpegPath = null,
    VideoEncoder Encoder = VideoEncoder.Nvenc,
    CaptureMethod Capture = CaptureMethod.Ddagrab,
    int MonitorIndex = 0,
    bool SystemAudio = true,
    Action<StreamReport>? Diagnostics = null);

/// <summary>Captures the desktop, encodes H.264 + AAC, and sends MPEG-TS over RTP with ffmpeg.</summary>
public sealed class FfmpegScreenStreamer(FfmpegStreamerOptions options) : IScreenStreamer
{
    /// <summary>The relay forwards at up to this rate (by default twice the bitrate), so keyframes still leave quickly.</summary>
    internal static long PacedBitsPerSecond(ScreenStreamRequest request) =>
        (long)(request.BitrateKbps * 1000L * request.Tuning.PaceMultiplier);

    public async Task<IScreenCast> StartAsync(ScreenStreamRequest request, CancellationToken cancellationToken)
    {
        var ffmpeg = FfmpegLocator.Find(options.FfmpegPath)
            ?? throw new FileNotFoundException("ffmpeg.exe was not found. Install it with: winget install Gyan.FFmpeg");

        var relay = PacedUdpRelay.Start(new IPEndPoint(request.Destination, request.RtpPort), PacedBitsPerSecond(request), options.Diagnostics,
            maxDelay: TimeSpan.FromMilliseconds(request.Tuning.MaxDelayMs));
        try
        {
            return StartFfmpeg(ffmpeg, request, relay);
        }
        catch
        {
            await relay.DisposeAsync();
            throw;
        }
    }

    private FfmpegCast StartFfmpeg(string ffmpeg, ScreenStreamRequest request, PacedUdpRelay relay)
    {
        var startInfo = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in FfmpegArguments.Build(request, options, relay.ListenEndPoint))
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = Process.Start(startInfo) ?? throw new InvalidOperationException("ffmpeg did not start.");
        LoopbackAudioPump? audio = null;
        if (options.SystemAudio)
        {
            audio = new LoopbackAudioPump(process.StandardInput.BaseStream, options.Diagnostics);
            audio.Start();
        }

        var description = string.Create(
            CultureInfo.InvariantCulture,
            $"{options.Capture} -> {options.Encoder}, {(options.SystemAudio ? "PC sound" : "silent")}, {request.Format.Width}x{request.Format.Height}@{request.Format.FramesPerSecond}, {request.BitrateKbps} kbps -> {request.Destination}:{request.RtpPort}");
        return new FfmpegCast(process, audio, relay, description);
    }
}

internal static class FfmpegArguments
{
    /// <param name="relay">The local <see cref="PacedUdpRelay"/> that forwards the stream to the projector.</param>
    private static string Shape(int width, int height, PictureFit picture) => picture switch
    {
        PictureFit.Fill => string.Create(CultureInfo.InvariantCulture, $"scale={width}:{height}:force_original_aspect_ratio=increase,crop={width}:{height}"),
        PictureFit.Stretch => string.Create(CultureInfo.InvariantCulture, $"scale={width}:{height},setsar=1"),
        _ => string.Create(CultureInfo.InvariantCulture, $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2"),
    };

    public static IEnumerable<string> Build(ScreenStreamRequest request, FfmpegStreamerOptions options, IPEndPoint relay)
    {
        var f = request.Format;
        var inv = CultureInfo.InvariantCulture;
        var fps = f.FramesPerSecond.ToString(inv);
        var kbps = request.BitrateKbps.ToString(inv) + "k";
        // The default 50 ms of encoder buffer keeps keyframes to ~60 KB (measured; 33 ms blurred them on the projector);
        // a 1 s buffer let one keyframe leave as ~360 packets in 10 ms, which Wi-Fi drops (and the sound packets with it).
        var tuning = request.Tuning;
        var bufsize = (request.BitrateKbps * tuning.KeyframeBufferMs / 1000).ToString(inv) + "k";
        var gop = (f.FramesPerSecond * tuning.KeyframeIntervalSeconds).ToString(inv);
        var playAhead = (tuning.ProjectorBufferMs / 1000.0).ToString("0.###", inv);
        var fit = Shape(f.Width, f.Height, request.Tuning.Picture) + ",format=yuv420p";

        string[] common = ["-hide_banner", "-loglevel", "warning", "-nostats"];
        string[] capture = options.Capture == CaptureMethod.Ddagrab
            ? ["-f", "lavfi", "-i", string.Create(inv, $"ddagrab=output_idx={options.MonitorIndex}:framerate={fps}:draw_mouse=1")]
            : ["-f", "gdigrab", "-framerate", fps, "-draw_mouse", "1", "-i", "desktop"];
        string[] audioInput = options.SystemAudio
            ? ["-f", "s16le", "-ar", LoopbackAudioPump.SampleRate.ToString(inv), "-ac", LoopbackAudioPump.Channels.ToString(inv), "-i", "pipe:0"]
            : ["-f", "lavfi", "-i", "anullsrc=channel_layout=stereo:sample_rate=48000"];
        string[] filter = ["-map", "0:v", "-map", "1:a", "-vf", options.Capture == CaptureMethod.Ddagrab ? "hwdownload,format=bgra," + fit : fit];
        // Whole keyframes: this projector's decoder shows a blocky, slowly-filling picture with intra
        // refresh, so the keyframes are kept small with the encoder buffer above instead.
        string[] video = options.Encoder == VideoEncoder.Nvenc
            ? ["-c:v", "h264_nvenc", "-preset", "p1", "-tune", "ull", "-rc", "cbr", "-zerolatency", "1", "-forced-idr", "1"]
            : ["-c:v", "libx264", "-preset", "ultrafast", "-tune", "zerolatency", "-x264-params", "repeat-headers=1"];
        string[] rate =
        [
            "-profile:v", "baseline", "-level:v", f.EncoderLevel,
            "-b:v", kbps, "-maxrate", kbps, "-bufsize", bufsize, "-g", gop, "-bf", "0",
        ];
        string[] audio = ["-c:a", "aac", "-b:a", "128k", "-ar", "48000", "-ac", "2"];
        // 7 TS packets (1316 bytes) + 12-byte RTP header per datagram, as Miracast sinks expect.
        // Plain udp:// to the local relay, which paces it to the projector; the payload is still RTP.
        string[] output =
        [
            "-f", "rtp_mpegts", "-muxdelay", playAhead, "-muxpreload", playAhead,
            "-rtp_muxer_options", "rtpflags=skip_rtcp", // RTCP would be relayed onto the projector's video port
            // one sound frame per packet: bundling them made sound arrive after its play time (measured), heard as blips
            "-mpegts_muxer_options", "pes_payload_size=0",
            string.Create(inv, $"udp://{relay.Address}:{relay.Port}?pkt_size=1328"),
        ];

        return [.. common, .. capture, .. audioInput, .. filter, .. video, .. rate, .. audio, .. output];
    }
}

internal sealed class FfmpegCast : IScreenCast
{
    private const int KeptErrorLines = 15;
    private readonly Process _process;
    private readonly LoopbackAudioPump? _audio;
    private readonly PacedUdpRelay _relay;
    private readonly Queue<string> _errors = new();
    private readonly Lock _gate = new();

    public FfmpegCast(Process process, LoopbackAudioPump? audio, PacedUdpRelay relay, string description)
    {
        _process = process;
        _audio = audio;
        _relay = relay;
        Description = description;
        _process.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data))
            {
                return;
            }

            lock (_gate)
            {
                _errors.Enqueue(e.Data);
                if (_errors.Count > KeptErrorLines)
                {
                    _errors.Dequeue();
                }
            }
        };
        _process.BeginErrorReadLine();
        Completion = _process.WaitForExitAsync();
    }

    public Task Completion { get; }

    public string Description { get; }

    public string? FailureDetail
    {
        get
        {
            lock (_gate)
            {
                return _errors.Count == 0 ? null : string.Join(Environment.NewLine, _errors);
            }
        }
    }

    /// <summary>
    /// Asks ffmpeg to finish (stop the audio, close stdin), and kills it if that has not worked within 3 s.
    /// The graceful part runs on its own task: if ffmpeg has stalled and stopped reading, writes to its stdin block,
    /// and only killing the process breaks the pipe and releases them.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_process.HasExited)
        {
            _audio?.Dispose();
            _process.Dispose();
            await _relay.DisposeAsync();
            return;
        }

        var graceful = Task.Run(AskToQuitAsync);
        try
        {
            await Task.WhenAll(graceful, Completion).WaitAsync(TimeSpan.FromSeconds(3));
        }
        catch (TimeoutException)
        {
            // ffmpeg did not finish by itself; killed below
        }

        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }

        await Completion;
        await graceful; // returns once the broken pipe has released any blocked write
        _process.Dispose();
        await _relay.DisposeAsync();
    }

    private async Task AskToQuitAsync()
    {
        _audio?.Dispose();
        try
        {
            if (_audio is null)
            {
                await _process.StandardInput.WriteAsync('q'); // ffmpeg's own "quit" key: flushes and exits cleanly
            }

            _process.StandardInput.Close(); // with PC sound, stdin is the audio pipe: EOF ends the input
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // stdin already closed or the process was killed; nothing left to ask
        }
    }
}

/// <summary>Finds ffmpeg.exe: explicit path, PATH, then winget's install locations.</summary>
internal static class FfmpegLocator
{
    public static string? Find(string? explicitPath)
    {
        if (!string.IsNullOrEmpty(explicitPath))
        {
            return File.Exists(explicitPath) ? explicitPath : null;
        }

        var onPath = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(dir => Path.Combine(dir.Trim(), "ffmpeg.exe"))
            .FirstOrDefault(File.Exists);
        if (onPath is not null)
        {
            return onPath;
        }

        var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet");
        var link = Path.Combine(winget, "Links", "ffmpeg.exe");
        if (File.Exists(link))
        {
            return link;
        }

        var packages = Path.Combine(winget, "Packages");
        return Directory.Exists(packages)
            ? Directory.EnumerateDirectories(packages, "Gyan.FFmpeg*")
                .SelectMany(d => Directory.EnumerateFiles(d, "ffmpeg.exe", SearchOption.AllDirectories))
                .FirstOrDefault()
            : null;
    }
}
