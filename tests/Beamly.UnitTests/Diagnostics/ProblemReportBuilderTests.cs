using Beamly.Application.Casting;
using Beamly.Application.Diagnostics;
using System.Web;
using Beamly.Domain.Ports;

namespace Beamly.UnitTests.Diagnostics;

public sealed class ProblemReportBuilderTests
{
    private static readonly SystemSnapshot Pc = new(
        "Windows 11 25H2 (build 26300.1)",
        [new WifiAdapterInfo("TP-Link Wireless MU-MIMO USB Adapter", "Realtek Semiconductor Corp.", "Yes (Graphics Driver: Yes, Wi-Fi Driver: Yes)")],
        ["NVIDIA GeForce RTX 3050"]);

    private static readonly string[] Log =
    [
        "12:00:01.000  Advertising as a Miracast source...",
        "12:00:03.000  Linked: PC 192.168.137.1 <-> projector 192.168.137.247",
        "12:00:03.100  <<< projector -> PC",
        "RTSP/1.0 200 OK",
        "wfd_audio_codecs: LPCM 00000003 00, AAC 00000007 00",
        "wfd_video_formats: 00 00 02 10 0001FFFF 1FFFFFFF 00000FFF 00 0000 0000 11 none none",
        "wfd_client_rtp_ports: RTP/AVP/UDP;unicast 1010 0 mode=play",
        "12:00:09.000  Attempt 1/3: SinkDidNotConnect. Retrying...",
    ];

    [Theory]
    [InlineData(CastStage.SinkNotFound, "Projector not found")]
    [InlineData(CastStage.SinkDidNotConnect, "Found, but never connects")]
    [InlineData(CastStage.NegotiationFailed, "Found, but never connects")]
    [InlineData(CastStage.LinkLost, "Connects, then drops or freezes")]
    [InlineData(CastStage.StreamFailed, "Connects, then drops or freezes")]
    public void Maps_the_last_result_to_the_forms_result_option(CastStage stage, string expected)
    {
        var report = ProblemReportBuilder.Build(Pc, "0.1.0", new CastReport(stage, null, null, []), Log);

        Assert.Equal(expected, report.ResultOption);
    }

    [Fact]
    public void Leaves_the_result_for_the_user_to_pick_when_they_stopped_the_cast_themselves()
    {
        var report = ProblemReportBuilder.Build(Pc, "0.1.0", new CastReport(CastStage.StoppedByUser, null, null, []), Log);

        Assert.Null(report.ResultOption);
    }

    [Fact]
    public void Puts_the_projectors_reply_first_and_redacts_the_log()
    {
        var report = ProblemReportBuilder.Build(Pc, "0.1.0", new CastReport(CastStage.SinkDidNotConnect, "timed out", null, []), Log);

        Assert.Contains("wfd_video_formats: 00 00 02 10 0001FFFF", report.LogField, StringComparison.Ordinal);
        Assert.True(
            report.LogField.IndexOf("wfd_audio_codecs", StringComparison.Ordinal)
            < report.LogField.IndexOf("Advertising", StringComparison.Ordinal),
            "the projector's capability reply should come before the full log");
        Assert.DoesNotContain("192.168.", report.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("192.168.", report.LogField, StringComparison.Ordinal);
        Assert.Contains("SinkDidNotConnect", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("TP-Link Wireless MU-MIMO USB Adapter", report.Markdown, StringComparison.Ordinal);
        Assert.Contains("NVIDIA GeForce RTX 3050", report.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Builds_a_prefilled_issue_url_for_the_compatibility_form()
    {
        var report = ProblemReportBuilder.Build(Pc, "0.1.0", new CastReport(CastStage.SinkNotFound, null, null, []), Log);

        var url = ProblemReportBuilder.ToIssueUrl(report, "https://github.com/louis8408/Beamly", Pc, "0.1.0");
        var query = HttpUtility.ParseQueryString(url.Query);

        Assert.Equal("/louis8408/Beamly/issues/new", url.AbsolutePath);
        Assert.Equal("compatibility-report.yml", query["template"]);
        Assert.Equal("Projector not found", query["result"]);
        Assert.Equal("0.1.0", query["version"]);
        Assert.Equal("Windows 11 25H2 (build 26300.1)", query["windows"]);
        Assert.Equal("TP-Link Wireless MU-MIMO USB Adapter (Realtek Semiconductor Corp.)", query["adapter"]);
        Assert.Equal("NVIDIA GeForce RTX 3050", query["gpu"]);
        Assert.Contains("wfd_video_formats", query["log"], StringComparison.Ordinal);
    }

    [Fact]
    public void Keeps_the_url_short_enough_for_browsers_by_trimming_the_log()
    {
        var longLog = Enumerable.Range(0, 5000).Select(i => $"12:00:00.000  keep-alive {i}").ToArray();
        var report = ProblemReportBuilder.Build(Pc, "0.1.0", null, longLog);

        var url = ProblemReportBuilder.ToIssueUrl(report, "https://github.com/louis8408/Beamly", Pc, "0.1.0", maxLength: 7000);

        Assert.True(url.AbsoluteUri.Length <= 7000, $"URL was {url.AbsoluteUri.Length} characters");
        Assert.Contains("attach", HttpUtility.ParseQueryString(url.Query)["log"], StringComparison.OrdinalIgnoreCase);
    }
}
