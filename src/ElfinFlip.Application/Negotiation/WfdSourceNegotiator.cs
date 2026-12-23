using System.Diagnostics.CodeAnalysis;
using ElfinFlip.Domain.Ports;
using ElfinFlip.Domain.Rtsp;
using ElfinFlip.Domain.Wfd;

namespace ElfinFlip.Application.Negotiation;

public sealed record CapabilityExchangeResult(
    bool Succeeded,
    WfdSinkCapabilities? Capabilities,
    IReadOnlyList<TranscriptEntry> Transcript,
    string? FailureReason);

/// <summary>
/// Runs the source side of the Wi-Fi Display capability exchange (M1 OPTIONS, M2 OPTIONS, M3 GET_PARAMETER).
/// </summary>
public sealed class WfdSourceNegotiator(IReadOnlyList<string>? requestedParameters = null)
{
    public static readonly IReadOnlyList<string> DefaultRequestedParameters =
    [
        "wfd_video_formats",
        "wfd_audio_codecs",
        "wfd_client_rtp_ports",
        "wfd_display_edid",
        "wfd_connector_type",
        "wfd_uibc_capability",
        "wfd_content_protection",
        "wfd_coupled_sink",
        "wfd_standby_resume_capability",
    ];

    public const string SourcePublicMethods = "org.wfa.wfd1.0, SETUP, TEARDOWN, PLAY, PAUSE, GET_PARAMETER, SET_PARAMETER";

    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded", Justification = "Fixed by the Wi-Fi Display specification.")]
    public const string WfdUri = "rtsp://localhost/wfd1.0";

    public IReadOnlyList<string> RequestedParameters { get; } = requestedParameters ?? DefaultRequestedParameters;

    public async Task<CapabilityExchangeResult> RunCapabilityExchangeAsync(IRtspConnection connection, CancellationToken cancellationToken)
    {
        using var channel = new WfdControlChannel(connection);
        return await RunCapabilityExchangeAsync(channel, cancellationToken);
    }

    public async Task<CapabilityExchangeResult> RunCapabilityExchangeAsync(WfdControlChannel channel, CancellationToken cancellationToken)
    {
        try
        {
            var m1 = channel.NextCSeq();
            await channel.SendAsync(RtspMessage.Request("OPTIONS", "*", m1, [new("Require", RtspMessage.WfdRequire)]), cancellationToken);
            await ExchangeOptionsAsync(channel, m1, cancellationToken);

            var m3 = channel.NextCSeq();
            await channel.SendAsync(
                RtspMessage.Request("GET_PARAMETER", WfdUri, m3, body: WfdParameterList.FormatNames(RequestedParameters)),
                cancellationToken);
            var reply = await channel.ReceiveResponseAsync(m3, "M3 (GET_PARAMETER)", cancellationToken);

            var capabilities = WfdSinkCapabilities.FromParameters(WfdParameterList.Parse(reply.Body));
            return new CapabilityExchangeResult(true, capabilities, channel.GetTranscript(), null);
        }
        catch (NegotiationFailedException ex)
        {
            return new CapabilityExchangeResult(false, null, channel.GetTranscript(), ex.Message);
        }
    }

    /// <summary>Waits for the sink's answer to our M1 and for its own M2 OPTIONS, in whichever order they arrive.</summary>
    private static async Task ExchangeOptionsAsync(WfdControlChannel channel, int m1, CancellationToken cancellationToken)
    {
        var m1Answered = false;
        var m2Answered = false;
        while (!(m1Answered && m2Answered))
        {
            var message = await channel.ReceiveAsync("M1/M2 (OPTIONS)", cancellationToken);
            if (message.IsResponse && message.CSeq == m1)
            {
                WfdControlChannel.EnsureOk(message, "M1 (OPTIONS)");
                m1Answered = true;
            }
            else if (message.Method == "OPTIONS")
            {
                await channel.SendAsync(
                    RtspMessage.Response(200, "OK", message.CSeq ?? 0, [new("Public", SourcePublicMethods)]),
                    cancellationToken);
                m2Answered = true;
            }
            else
            {
                await channel.AnswerUnexpectedAsync(message, cancellationToken);
            }
        }
    }
}
