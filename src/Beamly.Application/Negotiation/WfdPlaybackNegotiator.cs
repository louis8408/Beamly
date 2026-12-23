using System.Globalization;
using System.Net;
using Beamly.Domain.Rtsp;
using Beamly.Domain.Wfd;

namespace Beamly.Application.Negotiation;

public sealed record PlaybackStartResult(bool Succeeded, string? SessionId, string? FailureReason);

public enum PlaybackOutcome
{
    StoppedBySource,
    StoppedBySink,
    SinkDisconnected,
}

/// <summary>
/// Source side of M4–M8: commit to a format, trigger SETUP, answer SETUP/PLAY, keep the session alive, tear it down.
/// </summary>
public sealed class WfdPlaybackNegotiator(int sessionTimeoutSeconds = 30, TimeSpan? teardownGrace = null)
{
    private const string ServerPorts = "19000-19001";
    private readonly TimeSpan _teardownGrace = teardownGrace ?? TimeSpan.FromSeconds(3);

    public async Task<PlaybackStartResult> StartAsync(
        WfdControlChannel channel, WfdStreamFormat format, IPAddress sourceAddress, int sinkRtpPort, CancellationToken cancellationToken)
    {
        var sessionId = Random.Shared.NextInt64(10_000_000, 99_999_999).ToString(CultureInfo.InvariantCulture);
        try
        {
            var m4 = channel.NextCSeq();
            await channel.SendAsync(
                RtspMessage.Request("SET_PARAMETER", WfdSourceNegotiator.WfdUri, m4, body: WfdParameterList.FormatValues(
                [
                    new("wfd_video_formats", format.ToVideoFormatsParameter()),
                    new("wfd_audio_codecs", "AAC 00000001 00"),
                    new("wfd_presentation_URL", $"rtsp://{sourceAddress}/wfd1.0/streamid=0 none"),
                    new("wfd_client_rtp_ports", $"RTP/AVP/UDP;unicast {sinkRtpPort.ToString(CultureInfo.InvariantCulture)} 0 mode=play"),
                ])),
                cancellationToken);
            await channel.ReceiveResponseAsync(m4, "M4 (SET_PARAMETER format)", cancellationToken);

            var m5 = channel.NextCSeq();
            await channel.SendAsync(
                RtspMessage.Request("SET_PARAMETER", WfdSourceNegotiator.WfdUri, m5, body: "wfd_trigger_method: SETUP\r\n"),
                cancellationToken);
            await AnswerSetupAndPlayAsync(channel, m5, sessionId, sinkRtpPort, sessionTimeoutSeconds, cancellationToken);
            return new PlaybackStartResult(true, sessionId, null);
        }
        catch (NegotiationFailedException ex)
        {
            return new PlaybackStartResult(false, null, ex.Message);
        }
    }

    /// <summary>
    /// Keeps the session alive (M16) and serves sink requests until <paramref name="stopSignal"/> completes
    /// or the sink ends the session; on our stop, triggers TEARDOWN (M5) and answers the sink's M8.
    /// </summary>
    /// <summary>Waits for the task to finish, but no longer than the limit; its outcome is not observed here.</summary>
    private static async Task WaitAtMostAsync(Task task, TimeSpan limit)
    {
        try
        {
            await task.WaitAsync(limit);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException or IOException)
        {
            // gave up waiting, or the task ended badly; the caller handles the task itself afterwards
        }
    }

    public async Task<PlaybackOutcome> PlayUntilStoppedAsync(
        WfdControlChannel channel, string sessionId, TimeSpan keepAliveInterval, Task stopSignal, CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var reader = ServeSinkAsync(channel, lifetime.Token);
        var keepAlive = KeepAliveAsync(channel, sessionId, keepAliveInterval, lifetime.Token);

        var first = await Task.WhenAny(reader, stopSignal);
        if (first == reader)
        {
            await lifetime.CancelAsync();
            await IgnoreCancellationAsync(keepAlive);
            return await reader;
        }

        await SendTeardownTriggerAsync(channel, cancellationToken);
        await WaitAtMostAsync(reader, _teardownGrace);
        await lifetime.CancelAsync();
        await IgnoreCancellationAsync(keepAlive);
        await IgnoreCancellationAsync(reader);
        return PlaybackOutcome.StoppedBySource;
    }

    private static async Task AnswerSetupAndPlayAsync(
        WfdControlChannel channel, int m5, string sessionId, int sinkRtpPort, int sessionTimeoutSeconds, CancellationToken cancellationToken)
    {
        bool triggerAcknowledged = false, playAnswered = false;
        while (!(triggerAcknowledged && playAnswered))
        {
            var message = await channel.ReceiveAsync("M5 reply / M6 SETUP / M7 PLAY", cancellationToken);
            if (message.IsResponse && message.CSeq == m5)
            {
                WfdControlChannel.EnsureOk(message, "M5 (trigger SETUP)");
                triggerAcknowledged = true;
            }
            else if (message.Method == "SETUP")
            {
                var clientPort = ClientPort(message.GetHeader("Transport")) ?? sinkRtpPort.ToString(CultureInfo.InvariantCulture);
                await channel.SendAsync(
                    RtspMessage.Response(200, "OK", message.CSeq ?? 0,
                    [
                        new("Session", $"{sessionId};timeout={sessionTimeoutSeconds.ToString(CultureInfo.InvariantCulture)}"),
                        new("Transport", $"RTP/AVP/UDP;unicast;client_port={clientPort};server_port={ServerPorts}"),
                    ]),
                    cancellationToken);
            }
            else if (message.Method == "PLAY")
            {
                await channel.SendAsync(RtspMessage.Response(200, "OK", message.CSeq ?? 0, [new("Session", sessionId)]), cancellationToken);
                playAnswered = true;
            }
            else
            {
                await channel.AnswerUnexpectedAsync(message, cancellationToken);
            }
        }
    }

    private static async Task<PlaybackOutcome> ServeSinkAsync(WfdControlChannel channel, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                var message = await channel.ReceiveAsync("sink requests during playback", cancellationToken);
                await channel.AnswerUnexpectedAsync(message, cancellationToken);
                if (message.Method == "TEARDOWN")
                {
                    return PlaybackOutcome.StoppedBySink;
                }
            }
        }
        catch (NegotiationFailedException)
        {
            return PlaybackOutcome.SinkDisconnected;
        }
    }

    private static async Task KeepAliveAsync(WfdControlChannel channel, string sessionId, TimeSpan interval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(interval);
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            await channel.SendAsync(
                RtspMessage.Request("GET_PARAMETER", WfdSourceNegotiator.WfdUri, channel.NextCSeq(), [new("Session", sessionId)]),
                cancellationToken);
        }
    }

    private async Task SendTeardownTriggerAsync(WfdControlChannel channel, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_teardownGrace);
        try
        {
            await channel.SendAsync(
                RtspMessage.Request("SET_PARAMETER", WfdSourceNegotiator.WfdUri, channel.NextCSeq(), body: "wfd_trigger_method: TEARDOWN\r\n"),
                timeout.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
            // The sink is already gone; nothing to tear down.
        }
    }

    private static async Task IgnoreCancellationAsync(Task task)
    {
        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
            // expected when we stop the loop
        }
    }

    private static string? ClientPort(string? transport) =>
        transport?.Split(';').Select(p => p.Trim())
            .FirstOrDefault(p => p.StartsWith("client_port=", StringComparison.Ordinal))?["client_port=".Length..]
            .Split('-')[0];
}
