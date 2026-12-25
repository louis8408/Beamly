using System.Net;
using Beamly.Domain.Wfd;

namespace Beamly.Domain.Ports;

/// <summary>Where and how to send the RTP/MPEG-TS stream.</summary>
public sealed record ScreenStreamRequest(IPAddress Destination, int RtpPort, WfdStreamFormat Format, int BitrateKbps, StreamTuning? Tuning = null)
{
    /// <summary>The tuning to stream with; the defaults when none was given, always within the allowed ranges.</summary>
    public StreamTuning Tuning { get; init; } = (Tuning ?? new StreamTuning()).Normalized();
}

/// <summary>How the desktop is shaped to the projector's picture when their shapes differ.</summary>
public enum PictureFit
{
    /// <summary>The whole desktop, with black bars where the shapes differ.</summary>
    Fit,

    /// <summary>Fills the projector and cuts off what sticks out; on a wide screen, full-screen video fills it exactly.</summary>
    Fill,

    /// <summary>The whole desktop, squashed or stretched to the projector's shape.</summary>
    Stretch,
}

/// <summary>
/// The advanced streaming settings a user can adjust. The defaults are what worked best on the Elfin Flip.
/// </summary>
/// <param name="KeyframeBufferMs">Encoder buffer, as milliseconds of bitrate: bigger keyframes are sharper, smaller ones are easier on Wi-Fi.</param>
/// <param name="KeyframeIntervalSeconds">How often a whole picture is sent: longer blurs less often but recovers from loss more slowly.</param>
/// <param name="PaceMultiplier">The fastest the relay sends, as a multiple of the bitrate.</param>
/// <param name="MaxDelayMs">Packets that waited longer than this are dropped instead of sent late.</param>
/// <param name="ProjectorBufferMs">
/// How far ahead of playback the stream is timed; adds this much lag. Sound reaches ffmpeg ~13 ms behind the video,
/// so with 0 every sound frame arrived after its play time (blips); from 50 ffmpeg bundles sound frames again.
/// </param>
/// <param name="Picture">How a desktop of another shape (e.g. a 21:9 ultrawide) is fitted to the projector's 16:9 picture.</param>
public sealed record StreamTuning(
    int KeyframeBufferMs = 50,
    int KeyframeIntervalSeconds = 1,
    double PaceMultiplier = 2.0,
    int MaxDelayMs = 250,
    int ProjectorBufferMs = 30,
    PictureFit Picture = PictureFit.Fill)
{
    public static readonly (int Min, int Max) KeyframeBufferRange = (20, 1000);
    public static readonly (int Min, int Max) KeyframeIntervalRange = (1, 10);
    public static readonly (double Min, double Max) PaceRange = (1.2, 5.0);
    public static readonly (int Min, int Max) MaxDelayRange = (100, 2000);
    public static readonly (int Min, int Max) ProjectorBufferRange = (0, 500);

    public StreamTuning Normalized() => new(
        Math.Clamp(KeyframeBufferMs, KeyframeBufferRange.Min, KeyframeBufferRange.Max),
        Math.Clamp(KeyframeIntervalSeconds, KeyframeIntervalRange.Min, KeyframeIntervalRange.Max),
        Math.Clamp(PaceMultiplier, PaceRange.Min, PaceRange.Max),
        Math.Clamp(MaxDelayMs, MaxDelayRange.Min, MaxDelayRange.Max),
        Math.Clamp(ProjectorBufferMs, ProjectorBufferRange.Min, ProjectorBufferRange.Max),
        Enum.IsDefined(Picture) ? Picture : PictureFit.Fill);
}

/// <summary>A running capture + encode + send pipeline; disposing it stops the stream.</summary>
public interface IScreenCast : IAsyncDisposable
{
    /// <summary>Completes if the pipeline stops on its own (e.g. encoder crash).</summary>
    Task Completion { get; }

    string Description { get; }

    /// <summary>Why the pipeline stopped, if it did (e.g. the encoder's last error lines).</summary>
    string? FailureDetail { get; }
}

public interface IScreenStreamer
{
    Task<IScreenCast> StartAsync(ScreenStreamRequest request, CancellationToken cancellationToken);
}
