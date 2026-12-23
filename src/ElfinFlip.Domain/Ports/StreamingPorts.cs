using System.Net;
using ElfinFlip.Domain.Wfd;

namespace ElfinFlip.Domain.Ports;

/// <summary>Where and how to send the RTP/MPEG-TS stream.</summary>
public sealed record ScreenStreamRequest(IPAddress Destination, int RtpPort, WfdStreamFormat Format, int BitrateKbps);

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
