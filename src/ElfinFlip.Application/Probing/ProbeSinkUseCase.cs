using ElfinFlip.Application.Connection;
using ElfinFlip.Application.Negotiation;
using ElfinFlip.Domain.Ports;

namespace ElfinFlip.Application.Probing;

public enum ProbeStage
{
    SinkNotFound,
    WifiDirectConnectFailed,
    SinkDidNotConnect,
    NegotiationFailed,
    Succeeded,
}

public sealed record ProbeReport(
    ProbeStage Stage,
    IReadOnlyList<WfdSinkInfo> DiscoveredSinks,
    CapabilityExchangeResult? Negotiation,
    string? Detail);

/// <summary>Proof of concept: connect to a named sink and run only the capability exchange.</summary>
public sealed class ProbeSinkUseCase(SinkSessionOpener opener, WfdSourceNegotiator negotiator)
{
    public async Task<ProbeReport> RunAsync(SinkConnectionOptions options, IProgress<string> progress, CancellationToken cancellationToken)
    {
        var opened = await opener.OpenAsync(options, progress, cancellationToken);
        if (opened.Session is null)
        {
            return new ProbeReport(ToStage(opened.Failure!.Value), opened.DiscoveredSinks, null, opened.Detail);
        }

        await using var session = opened.Session;
        progress.Report("Negotiating...");
        var result = await negotiator.RunCapabilityExchangeAsync(session.Connection, cancellationToken);
        return new ProbeReport(
            result.Succeeded ? ProbeStage.Succeeded : ProbeStage.NegotiationFailed,
            opened.DiscoveredSinks,
            result,
            result.FailureReason);
    }

    private static ProbeStage ToStage(SinkConnectionFailure failure) => failure switch
    {
        SinkConnectionFailure.SinkNotFound => ProbeStage.SinkNotFound,
        SinkConnectionFailure.WifiDirectConnectFailed => ProbeStage.WifiDirectConnectFailed,
        _ => ProbeStage.SinkDidNotConnect,
    };
}
