using System.Diagnostics;
using System.Globalization;
using Beamly.Application.Casting;
using Beamly.Application.Diagnostics;
using Beamly.Domain.Ports;

namespace Beamly.Tray;

/// <summary>Saves a redacted report of the last attempt and opens the pre-filled GitHub form next to it.</summary>
internal sealed class ProblemReporter(ISystemInfoProvider systemInfo)
{
    public static string Folder { get; } = Path.Combine(AppInfo.DataFolder, "reports");

    public async Task<string> ReportAsync(string? receiverName, CastReport? lastResult, IReadOnlyList<string> attemptLines)
    {
        var system = await systemInfo.CaptureAsync(CancellationToken.None);
        var privateWords = new Dictionary<string, string>
        {
            [Environment.UserName] = "<user>",
            [Environment.MachineName] = "<pc>",
        };
        if (!string.IsNullOrWhiteSpace(receiverName))
        {
            privateWords[receiverName] = "<projector name>";
        }

        var report = ProblemReportBuilder.Build(system, AppInfo.Version, lastResult, attemptLines, privateWords);
        Directory.CreateDirectory(Folder);
        var file = Path.Combine(Folder, $"beamly-report-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.md");
        await File.WriteAllTextAsync(file, report.Markdown);

        Open(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{file}\""));
        Open(new ProcessStartInfo(ProblemReportBuilder.ToIssueUrl(report, AppInfo.RepositoryUrl, system, AppInfo.Version).AbsoluteUri)
        {
            UseShellExecute = true,
        });
        return file;
    }

    private static void Open(ProcessStartInfo start) => Process.Start(start)?.Dispose();
}
