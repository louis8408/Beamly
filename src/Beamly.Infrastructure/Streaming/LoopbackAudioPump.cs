using System.Diagnostics;
using Beamly.Domain.Ports;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Beamly.Infrastructure.Streaming;

/// <summary>
/// Captures whatever the PC is playing (WASAPI loopback on the default output) as 48 kHz 16-bit stereo PCM
/// and writes it to ffmpeg's stdin, inserting silence while Windows delivers nothing.
/// </summary>
internal sealed class LoopbackAudioPump : IDisposable
{
    public const int SampleRate = 48_000;
    public const int Channels = 2;
    private const int BlockAlign = Channels * 2;
    private const int BytesPerSecond = SampleRate * BlockAlign;
    private static readonly TimeSpan Slack = TimeSpan.FromMilliseconds(60);
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan ReportEvery = TimeSpan.FromSeconds(10);

    private readonly Stream _sink;
    private readonly WasapiRecorder _capture;
    private readonly Stopwatch _clock = new();
    private readonly Lock _gate = new();
    private readonly Timer _silenceTimer;
    private readonly AudioStatistics _stats = new(BytesPerSecond);
    private readonly Action<StreamReport>? _report;
    private TimeSpan _lastReport;
    private TimeSpan? _lastCapture;
    private long _bytesWritten;
    private bool _stopped;

    /// <param name="report">Gets a line every 10 s about captured sound and added silence.</param>
    public LoopbackAudioPump(Stream sink, Action<StreamReport>? report = null)
    {
        _sink = sink;
        _report = report;
        _capture = new WasapiRecorderBuilder()
            .WithLoopbackCapture()
            .WithFormat(new WaveFormat(SampleRate, 16, Channels))
            .WithBufferLength(20)
            .Build();
        _capture.DataAvailable += (buffer, _, _, _) => Write(buffer);
        _silenceTimer = new Timer(_ => PadSilence(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        _clock.Start();
        _capture.StartRecording();
        _silenceTimer.Change(TimeSpan.Zero, Tick);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _stopped = true;
        }

        _silenceTimer.Dispose();
        _capture.StopRecording();
        _capture.Dispose();
    }

    /// <summary>
    /// Runs every 20 ms on the thread pool. If a write is still in progress (ffmpeg stopped reading and the pipe is
    /// full), this round is skipped: waiting for the lock piled up a pool thread every 20 ms until the pool ran dry
    /// and stopping the cast could not run (seen in a hang dump).
    /// </summary>
    private void PadSilence()
    {
        SoundReport? report = null;
        if (!_gate.TryEnter())
        {
            return;
        }

        try
        {
            var now = _clock.Elapsed;
            var needed = SilencePadding.BytesNeeded(now, _bytesWritten, BytesPerSecond, BlockAlign, Slack, now - _lastCapture);
            if (needed > 0)
            {
                _stats.Padded(needed, now);
                WriteLocked(new byte[needed]);
            }

            if (_report is not null && now - _lastReport >= ReportEvery)
            {
                report = _stats.Report(now);
                _lastReport = now;
            }
        }
        finally
        {
            _gate.Exit();
        }

        if (report is not null)
        {
            _report!(report); // outside the lock: the log write must not hold up the sound
        }
    }

    private void Write(ReadOnlySpan<byte> buffer)
    {
        lock (_gate)
        {
            _lastCapture = _clock.Elapsed;
            _stats.Captured(buffer.Length, _lastCapture.Value);
            WriteLocked(buffer);
        }
    }

    private void WriteLocked(ReadOnlySpan<byte> buffer)
    {
        if (_stopped || buffer.IsEmpty)
        {
            return;
        }

        try
        {
            _sink.Write(buffer);
            _bytesWritten += buffer.Length;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            _stopped = true; // ffmpeg exited; its Completion reports why
        }
    }
}

internal static class SilencePadding
{
    /// <summary>Windows has stopped delivering sound (the PC went quiet) once nothing arrived for this long.</summary>
    public static readonly TimeSpan QuietAfter = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// How much silence to insert so the audio clock never falls more than <paramref name="slack"/> behind real time.
    /// Nothing while Windows is still delivering (<paramref name="sinceLastCapture"/> under <see cref="QuietAfter"/>):
    /// silence slipped in between its bursts is heard as a tick.
    /// </summary>
    /// <param name="sinceLastCapture">Time since Windows last delivered sound; null if it never has.</param>
    public static int BytesNeeded(TimeSpan elapsed, long bytesWritten, int bytesPerSecond, int blockAlign, TimeSpan slack, TimeSpan? sinceLastCapture)
    {
        if (sinceLastCapture < QuietAfter)
        {
            return 0;
        }

        var due = (long)((elapsed - slack).TotalSeconds * bytesPerSecond);
        var behind = due - bytesWritten;
        return behind <= 0 ? 0 : (int)(behind - (behind % blockAlign));
    }
}
