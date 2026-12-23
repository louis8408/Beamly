using System.Globalization;
using System.Text;
using Beamly.Application.Casting;
using Beamly.Domain.Ports;

namespace Beamly.Application.Diagnostics;

/// <summary>What the user is about to share: a markdown file and the matching pre-filled GitHub form.</summary>
public sealed record ProblemReport(
    string Title,
    string? ResultOption,
    string Markdown,
    string LogField,
    IReadOnlyList<string> ProjectorReply,
    IReadOnlyList<string> LogTail);

public static class ProblemReportBuilder
{
    private const int LogTailLines = 200;
    private const string Shortened = "(Log shortened to fit the form. Please attach the report file Beamly saved for the full log.)";

    public static ProblemReport Build(
        SystemSnapshot system, string appVersion, CastReport? lastResult, IReadOnlyList<string> logLines,
        IReadOnlyDictionary<string, string>? privateWords = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(logLines);

        var redacted = logLines.Select(line => LogRedactor.Redact(line, privateWords)).ToList();
        var reply = redacted.Where(line => line.StartsWith("wfd_", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        var tail = redacted.Skip(Math.Max(0, redacted.Count - LogTailLines)).ToList();
        var result = ResultOptionFor(lastResult?.Stage);
        var lastText = "no cast attempted since Beamly started";
        if (lastResult is not null)
        {
            var detail = lastResult.Detail is null ? string.Empty : " - " + LogRedactor.Redact(lastResult.Detail, privateWords);
            lastText = $"{lastResult.Stage}{detail}";
        }

        var md = new StringBuilder()
            .AppendLine("# Beamly problem report")
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"- **Beamly version:** {appVersion}")
            .AppendLine(CultureInfo.InvariantCulture, $"- **Windows:** {system.WindowsVersion}")
            .AppendLine(CultureInfo.InvariantCulture, $"- **Wi-Fi adapter:** {DescribeAdapters(system, withMiracast: true)}")
            .AppendLine(CultureInfo.InvariantCulture, $"- **Graphics:** {string.Join(", ", system.Gpus)}")
            .AppendLine(CultureInfo.InvariantCulture, $"- **Last result:** {lastText}")
            .AppendLine()
            .AppendLine("## Projector reply (capabilities)")
            .AppendLine()
            .AppendLine("```text")
            .AppendLine(reply.Count == 0 ? "(the projector did not reply during this attempt)" : string.Join('\n', reply))
            .AppendLine("```")
            .AppendLine()
            .AppendLine("## Log (addresses and names removed)")
            .AppendLine()
            .AppendLine("```text")
            .AppendLine(string.Join('\n', tail))
            .AppendLine("```")
            .ToString();

        return new ProblemReport(
            $"[Receiver] <brand and model>: {result ?? "<result>"}", result, md, LogFieldFor(reply, tail, shortened: false), reply, tail);
    }

    public static Uri ToIssueUrl(ProblemReport report, string repositoryUrl, SystemSnapshot system, string appVersion, int maxLength = 7000)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(system);

        var tail = report.LogTail.ToList();
        var shortened = false;
        while (true)
        {
            var url = BuildUrl(report, repositoryUrl, system, appVersion, LogFieldFor(report.ProjectorReply, tail, shortened));
            if (url.Length <= maxLength || (tail.Count == 0 && shortened))
            {
                return new Uri(url);
            }

            shortened = true;
            tail = tail.Skip(Math.Max(1, tail.Count / 2)).ToList(); // keep the most recent half
        }
    }

    private static string BuildUrl(ProblemReport report, string repositoryUrl, SystemSnapshot system, string appVersion, string logField)
    {
        var fields = new List<(string, string?)>
        {
            ("template", "compatibility-report.yml"),
            ("title", report.Title),
            ("result", report.ResultOption),
            ("windows", system.WindowsVersion),
            ("adapter", DescribeAdapters(system, withMiracast: false)),
            ("gpu", string.Join(", ", system.Gpus)),
            ("version", appVersion),
            ("log", logField),
        };

        var query = string.Join('&', fields
            .Where(f => !string.IsNullOrEmpty(f.Item2))
            .Select(f => $"{f.Item1}={Uri.EscapeDataString(f.Item2!)}"));
        return $"{repositoryUrl.TrimEnd('/')}/issues/new?{query}";
    }

    private static string LogFieldFor(IReadOnlyList<string> reply, IReadOnlyList<string> tail, bool shortened)
    {
        var text = new StringBuilder()
            .AppendLine("Projector reply:")
            .AppendLine(reply.Count == 0 ? "(none)" : string.Join('\n', reply))
            .AppendLine()
            .AppendLine("Log:");
        if (shortened)
        {
            text.AppendLine(Shortened);
        }

        return text.Append(string.Join('\n', tail)).ToString();
    }

    private static string DescribeAdapters(SystemSnapshot system, bool withMiracast) =>
        system.WifiAdapters.Count == 0
            ? "none found"
            : string.Join("; ", system.WifiAdapters.Select(a =>
                $"{a.Name} ({a.Vendor}){(withMiracast ? $", Miracast: {a.WirelessDisplay}" : string.Empty)}"));

    private static string? ResultOptionFor(CastStage? stage) => stage switch
    {
        CastStage.SinkNotFound => "Projector not found",
        CastStage.WifiDirectConnectFailed or CastStage.SinkDidNotConnect or CastStage.NegotiationFailed
            or CastStage.NoCompatibleFormat or CastStage.PlaybackRejected => "Found, but never connects",
        CastStage.LinkLost or CastStage.SinkDisconnected or CastStage.StoppedBySink or CastStage.StreamFailed
            => "Connects, then drops or freezes",
        _ => null,
    };
}
