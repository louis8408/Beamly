using Beamly.Application.Diagnostics;
using Beamly.Domain.Ports;

namespace Beamly.UnitTests.Diagnostics;

public sealed class DiagnosticsHistoryTests
{
    private static readonly DateTime Start = new(2026, 12, 25, 22, 0, 0, DateTimeKind.Local);

    private static WifiSendReport Wifi(double mbps = 8.4, long sent = 8000, long dropped = 0, int errors = 0, double waitMs = 50) =>
        new(10, sent, mbps, dropped, errors, null, waitMs);

    private static SoundReport Sound(long capturedMs = 10_000, long silenceMs = 0, int gaps = 0, double waitMs = 10) =>
        new(10, capturedMs, silenceMs, gaps, waitMs);

    [Fact]
    public void Has_four_wifi_and_four_sound_series_in_a_fixed_order()
    {
        var history = new DiagnosticsHistory();

        Assert.Equal(
            ["Sent", "Dropped late", "Send errors", "Longest wait"],
            history.Series.Where(s => s.Group == MetricGroup.WiFi).Select(s => s.Name));
        Assert.Equal(
            ["Sound captured", "Silence added", "Gaps while playing", "Longest wait for Windows"],
            history.Series.Where(s => s.Group == MetricGroup.Sound).Select(s => s.Name));
    }

    [Fact]
    public void Adds_one_point_per_report_to_each_series_of_its_group()
    {
        var history = new DiagnosticsHistory();

        history.Add(Wifi(mbps: 8.4, dropped: 80, sent: 7920), Start);
        history.Add(Sound(gaps: 2), Start.AddSeconds(1));

        Assert.Equal(8.4, history.Find("Sent").Points.Single().Value);
        Assert.Equal(1.0, history.Find("Dropped late").Points.Single().Value, precision: 3);
        Assert.Equal(2, history.Find("Gaps while playing").Points.Single().Value);
        Assert.Equal(Start, history.Find("Sent").Points.Single().At);
    }

    [Theory]
    [InlineData("Dropped late", 0.4, false)]
    [InlineData("Dropped late", 0.6, true)]
    [InlineData("Send errors", 1, true)]
    [InlineData("Gaps while playing", 0, false)]
    [InlineData("Gaps while playing", 1, true)]
    [InlineData("Longest wait for Windows", 80, true)]
    [InlineData("Sent", 0.1, false)] // a low rate can just be a still picture
    public void Marks_values_worth_a_look(string series, double value, bool marked)
    {
        var history = new DiagnosticsHistory();

        Assert.Equal(marked, history.Find(series).IsWorthALook(value));
    }

    [Fact]
    public void Starts_empty_again_for_a_new_cast()
    {
        var history = new DiagnosticsHistory();
        history.Add(Wifi(), Start);
        history.Add(Sound(), Start);

        history.Clear();

        Assert.All(history.Series, s => Assert.Empty(s.Points));
    }

    [Fact]
    public void Keeps_at_most_a_few_hours_of_points()
    {
        var history = new DiagnosticsHistory();
        for (var i = 0; i < DiagnosticsHistory.MaxPoints + 10; i++)
        {
            history.Add(Wifi(mbps: i), Start.AddSeconds(i * 10));
        }

        var sent = history.Find("Sent").Points;
        Assert.Equal(DiagnosticsHistory.MaxPoints, sent.Count);
        Assert.Equal(10, sent[0].Value); // the oldest ones went first
    }

    [Theory]
    [InlineData("Longest wait for Windows", 100)] // 10 vs 11 ms must not look like spikes
    [InlineData("Longest wait", 300)]
    [InlineData("Sound captured", 10_000)]
    [InlineData("Dropped late", 1)]
    [InlineData("Gaps while playing", 1)]
    public void Scales_each_chart_so_normal_values_look_flat(string series, double minimumTop) =>
        Assert.Equal(minimumTop, new DiagnosticsHistory().Find(series).MinimumAxisTop);
}
