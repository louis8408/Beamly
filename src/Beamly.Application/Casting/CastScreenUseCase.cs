using Beamly.Application.Connection;
using Beamly.Application.Negotiation;
using Beamly.Domain.Ports;
using Beamly.Domain.Wfd;

namespace Beamly.Application.Casting;

public sealed record CastOptions(
    SinkConnectionOptions Connection,
    CeaResolution PreferredResolution,
    int BitrateKbps,
    TimeSpan KeepAliveInterval,
    Action<TranscriptEntry>? OnMessage = null,
    Action? OnStreaming = null,
    Action<CastStep>? OnStep = null,
    StreamTuning? Tuning = null);

public enum CastStage
{
    SinkNotFound,
    WifiDirectConnectFailed,
    SinkDidNotConnect,
    NegotiationFailed,
    NoCompatibleFormat,
    PlaybackRejected,
    StreamFailed,
    StoppedByUser,
    StoppedBySink,
    SinkDisconnected,
    LinkLost,
}

/// <param name="FoundReceivers">Names of the receivers that were seen, when the wanted one was not found.</param>
public sealed record CastReport(
    CastStage Stage,
    string? Detail,
    WfdStreamFormat? Format,
    IReadOnlyList<TranscriptEntry> Transcript,
    IReadOnlyList<string>? FoundReceivers = null);

/// <summary>Connect to a sink, negotiate a format, and stream the screen until stopped.</summary>
public sealed class CastScreenUseCase(
    SinkSessionOpener opener,
    WfdSourceNegotiator capabilityNegotiator,
    WfdPlaybackNegotiator playbackNegotiator,
    IScreenStreamer streamer)
{
    /// <param name="stopToken">Cancel to stop casting; the session is then torn down gracefully.</param>
    public async Task<CastReport> RunAsync(CastOptions options, IProgress<string> progress, CancellationToken stopToken)
    {
        var connection = options.Connection with
        {
            OnSinkFound = sink =>
            {
                options.Connection.OnSinkFound?.Invoke(sink);
                options.OnStep?.Invoke(CastStep.Connecting);
            },
        };
        var opened = await opener.OpenAsync(connection, progress, stopToken);
        if (opened.Session is null)
        {
            var failure = ToStage(opened.Failure!.Value);
            var found = failure == CastStage.SinkNotFound ? opened.DiscoveredSinks.Select(s => s.Name).ToList() : null;
            return new CastReport(failure, opened.Detail, null, [], found);
        }

        options.OnStep?.Invoke(CastStep.Negotiating);

        await using var session = opened.Session;
        using var channel = new WfdControlChannel(session.Connection, options.OnMessage);

        var capabilities = await capabilityNegotiator.RunCapabilityExchangeAsync(channel, stopToken);
        if (!capabilities.Succeeded)
        {
            return new CastReport(CastStage.NegotiationFailed, capabilities.FailureReason, null, channel.GetTranscript());
        }

        var format = WfdStreamFormat.Choose(capabilities.Capabilities!, options.PreferredResolution);
        var rtpPort = capabilities.Capabilities!.RtpPort;
        if (format is null || rtpPort is null)
        {
            return new CastReport(CastStage.NoCompatibleFormat, "The sink offers no H.264 baseline mode or RTP port we can use.", null, channel.GetTranscript());
        }

        progress.Report($"Format: {format.Width}x{format.Height}@{format.FramesPerSecond} H.264 baseline level {format.EncoderLevel} -> UDP {rtpPort}.");
        var start = await playbackNegotiator.StartAsync(channel, format, session.Link.LocalAddress, rtpPort.Value, stopToken);
        if (!start.Succeeded)
        {
            return new CastReport(CastStage.PlaybackRejected, start.FailureReason, format, channel.GetTranscript());
        }

        await using var stream = await streamer.StartAsync(
            new ScreenStreamRequest(session.Link.RemoteAddress, rtpPort.Value, format, options.BitrateKbps, options.Tuning), stopToken);
        progress.Report($"Streaming ({stream.Description}).");
        options.OnStreaming?.Invoke();
        options.OnStep?.Invoke(CastStep.Streaming);

        var stoppedByUser = Task.Delay(Timeout.Infinite, stopToken).ContinueWith(_ => { }, TaskScheduler.Default);
        var stop = Task.WhenAny(stoppedByUser, stream.Completion, session.Link.Disconnected);
        var outcome = await playbackNegotiator.PlayUntilStoppedAsync(
            channel, start.SessionId!, options.KeepAliveInterval, stop, CancellationToken.None);

        var stage = outcome switch
        {
            _ when session.Link.Disconnected.IsCompleted => CastStage.LinkLost,
            PlaybackOutcome.StoppedBySink => CastStage.StoppedBySink,
            PlaybackOutcome.SinkDisconnected => CastStage.SinkDisconnected,
            _ when stream.Completion.IsCompleted && !stopToken.IsCancellationRequested => CastStage.StreamFailed,
            _ => CastStage.StoppedByUser,
        };
        var detail = stage switch
        {
            CastStage.StreamFailed => "The encoder stopped: " + stream.FailureDetail,
            CastStage.LinkLost => "Windows reported the Wi-Fi Direct link as disconnected.",
            _ => null,
        };
        return new CastReport(stage, detail, format, channel.GetTranscript());
    }

    private static CastStage ToStage(SinkConnectionFailure failure) => failure switch
    {
        SinkConnectionFailure.SinkNotFound => CastStage.SinkNotFound,
        SinkConnectionFailure.WifiDirectConnectFailed => CastStage.WifiDirectConnectFailed,
        _ => CastStage.SinkDidNotConnect,
    };
}
