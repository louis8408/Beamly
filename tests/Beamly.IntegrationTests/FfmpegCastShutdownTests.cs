using System.Diagnostics;
using System.Net;
using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

/// <summary>
/// Regression test: when ffmpeg stalls (e.g. the screen stops producing frames) it stops reading the audio pipe,
/// the pipe fills, and the audio pump's write blocks. Stopping the cast must still finish promptly.
/// </summary>
[Trait("Category", "Desktop")] // needs an audio output device for WASAPI loopback
public sealed class FfmpegCastShutdownTests
{
    [Fact]
    public async Task Stops_promptly_even_when_the_encoder_has_stopped_reading_audio()
    {
        // Stands in for a stalled ffmpeg: keeps running and never reads stdin.
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var process = Process.Start(new ProcessStartInfo(powershell, "-NoProfile -NonInteractive -Command Start-Sleep -Seconds 120")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        })!;
        var audio = new LoopbackAudioPump(process.StandardInput.BaseStream);
        audio.Start();
        var relay = PacedUdpRelay.Start(new IPEndPoint(IPAddress.Loopback, 9), bitsPerSecond: 1_000_000);
        var cast = new FfmpegCast(process, audio, relay, "stalled encoder");
        await Task.Delay(TimeSpan.FromSeconds(2)); // silence padding alone fills the pipe in well under a second

        var stopping = Stopwatch.StartNew();
        await cast.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(15));

        Assert.True(cast.Completion.IsCompleted);
        Assert.InRange(stopping.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(10));
    }
}
