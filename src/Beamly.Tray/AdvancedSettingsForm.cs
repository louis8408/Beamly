using System.Globalization;
using Beamly.Application.Diagnostics;
using Beamly.Domain.Ports;

namespace Beamly.Tray;

/// <summary>
/// The advanced settings (who runs the connection and the stream tuning) with live diagnostics from the running cast,
/// so a user can change a value, cast again and see whether fewer packets are dropped.
/// Closing the window only hides it.
/// </summary>
internal sealed class AdvancedSettingsForm : Form
{
    private const string NoCast = "Nothing to show yet. Start a cast; the numbers update every 10 seconds.";

    private readonly RadioButton _projectorRuns = new() { Text = "The projector runs it (recommended)", AutoSize = true };
    private readonly RadioButton _pcRuns = new() { Text = "This PC runs it", AutoSize = true };
    private readonly NumericUpDown _keyframeBuffer = Number(StreamTuning.KeyframeBufferRange.Min, StreamTuning.KeyframeBufferRange.Max, 10, 0);
    private readonly NumericUpDown _keyframeInterval = Number(StreamTuning.KeyframeIntervalRange.Min, StreamTuning.KeyframeIntervalRange.Max, 1, 0);
    private readonly NumericUpDown _pace = Number((decimal)StreamTuning.PaceRange.Min, (decimal)StreamTuning.PaceRange.Max, 0.1m, 1);
    private readonly NumericUpDown _maxDelay = Number(StreamTuning.MaxDelayRange.Min, StreamTuning.MaxDelayRange.Max, 50, 0);
    private readonly ComboBox _picture = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly NumericUpDown _projectorBuffer = Number(StreamTuning.ProjectorBufferRange.Min, StreamTuning.ProjectorBufferRange.Max, 50, 0);
    private readonly Label _rating = Ui.Text(NoCast);
    private readonly Label _advice = Ui.Text(string.Empty);
    private readonly DiagnosticsHistory _history = new();
    private readonly List<MetricChart> _charts = [];

    public AdvancedSettingsForm()
    {
        Ui.StyleDialog(this, "Beamly - Advanced settings");
        _picture.Items.AddRange(["Fit (whole desktop, black bars)", "Fill (whole projector, cuts off the sides)", "Stretch (whole desktop, squashed)"]);
        TopMost = false; // stays open next to the cast; the user brings it forward from the tray menu
        _rating.Font = new Font(_rating.Font, FontStyle.Bold);

        var save = new Button { Text = "Save", AutoSize = true };
        var cancel = new Button { Text = "Close", AutoSize = true };
        var reset = new Button { Text = "Reset to defaults", AutoSize = true };
        var logs = new Button { Text = "Open logs folder", AutoSize = true };
        save.Click += (_, _) =>
        {
            Saved?.Invoke(_pcRuns.Checked ? LinkOwner.ThisPc : LinkOwner.Projector, Tuning());
            Hide();
        };
        cancel.Click += (_, _) => Hide();
        reset.Click += (_, _) => Fill(LinkOwner.Projector, new StreamTuning());
        logs.Click += (_, _) => OpenLogsRequested?.Invoke();
        AcceptButton = save;
        CancelButton = cancel;

        var settings = Column(
            Ui.Heading("Advanced settings"),
            Ui.Text("Changes apply from the next cast. If the picture breaks up or the sound ticks, change one value at a time "
                + "and watch the diagnostics."),
            Section("Connection"),
            Ui.Row(FlowDirection.TopDown, _projectorRuns, _pcRuns),
            Ui.Text("Which side runs the Wi-Fi Direct connection and picks its channel. Many USB adapters can only use 2.4 GHz "
                + "when the PC runs it. Beamly pairs again by itself when you change this."),
            Section("Picture"),
            _picture,
            Ui.Text("Fit shows the whole desktop with black bars if your screen has another shape than the projector "
                + "(e.g. an ultrawide). Fill uses the whole projector and cuts off the sides: best for full-screen video. "
                + "Stretch squashes the whole desktop to fit."),
            Section("Streaming"),
            Grid(
                ("Keyframe size", _keyframeBuffer, "ms of bitrate. Higher is sharper, lower is easier on Wi-Fi. Default 50."),
                ("Keyframe every", _keyframeInterval, "seconds. Longer blurs less often but recovers from glitches more slowly. Default 1."),
                ("Send pace", _pace, "times the bitrate. Lower is smoother on Wi-Fi, higher gets keyframes out faster. Default 2."),
                ("Maximum delay", _maxDelay, "ms. Packets that waited longer are dropped instead of sent late; limits lag. Default 250."),
                ("Projector buffer", _projectorBuffer, "ms. Gives the projector time to spare, against blips in the sound; adds this much lag. Default 30.")));
        var diagnostics = Column(
            Ui.Heading("Diagnostics for this cast"),
            _rating,
            _advice,
            Charts(MetricGroup.WiFi, "Wi-Fi (this PC's side)"),
            Charts(MetricGroup.Sound, "Sound"),
            Ui.Text("Red dots are worth a look. Hover over a chart to see the time and value."));
        diagnostics.Margin = new Padding(24, 0, 0, 0);

        Ui.Layout(
            this,
            Ui.Row(FlowDirection.LeftToRight, settings, diagnostics),
            Ui.Row(FlowDirection.RightToLeft, cancel, save, reset, logs));
    }

    /// <summary>Raised with the chosen values when the user saves.</summary>
    public event Action<LinkOwner, StreamTuning>? Saved;

    public event Action? OpenLogsRequested;

    public void Present(LinkOwner owner, StreamTuning tuning)
    {
        Fill(owner, tuning);
        if (!Visible)
        {
            Show();
        }

        WindowState = FormWindowState.Normal;
        Activate();
    }

    /// <summary>Empties the charts for a new cast; safe to call from any thread.</summary>
    public void BeginCast()
    {
        if (!IsHandleCreated)
        {
            return;
        }

        BeginInvoke(() =>
        {
            _history.Clear();
            _rating.Text = NoCast;
            _advice.Text = string.Empty;
            _charts.ForEach(c => c.Invalidate());
        });
    }

    /// <summary>Shows a report from the running cast; safe to call from any thread.</summary>
    public void ShowReport(StreamReport report)
    {
        if (!IsHandleCreated)
        {
            return;
        }

        BeginInvoke(() =>
        {
            _history.Add(report, DateTime.Now);
            if (report is WifiSendReport wifi)
            {
                var health = StreamHealth.Rate(wifi);
                _rating.Text = $"Connection: {health.Label} ({wifi.DropPercent.ToString("F1", CultureInfo.CurrentCulture)}% of packets dropped)";
                _advice.Text = health.Advice;
            }

            _charts.ForEach(c => c.Invalidate());
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnFormClosing(e);
    }

    private static TableLayoutPanel Column(params Control[] controls)
    {
        var column = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            MinimumSize = new Size(Ui.TextWidth, 0),
            Margin = Padding.Empty,
        };
        foreach (var control in controls)
        {
            column.Controls.Add(control);
        }

        return column;
    }

    private GroupBox Charts(MetricGroup group, string title)
    {
        var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill, Margin = Padding.Empty };
        foreach (var series in _history.Series.Where(s => s.Group == group))
        {
            var chart = new MetricChart(series);
            _charts.Add(chart);
            grid.Controls.Add(chart);
        }

        var box = new GroupBox { Text = title, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(8, 4, 0, 0), Margin = new Padding(0, 0, 0, 8) };
        box.Controls.Add(grid);
        return box;
    }

    private static NumericUpDown Number(decimal min, decimal max, decimal step, int decimals) => new()
    {
        Minimum = min,
        Maximum = max,
        Increment = step,
        DecimalPlaces = decimals,
        Width = 80,
    };

    private static Label Section(string text)
    {
        var label = Ui.Text(text);
        label.Font = new Font(label.Font, FontStyle.Bold);
        label.Margin = new Padding(0, 12, 0, 4);
        return label;
    }

    private static TableLayoutPanel Grid(params (string Name, Control Input, string Hint)[] rows)
    {
        var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Fill, Margin = Padding.Empty };
        foreach (var (name, input, hint) in rows)
        {
            grid.Controls.Add(new Label { Text = name, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 6) });
            grid.Controls.Add(input);
            grid.Controls.Add(new Label { Text = hint, AutoSize = true, MaximumSize = new Size(300, 0), Anchor = AnchorStyles.Left, Margin = new Padding(8, 6, 0, 6) });
        }

        return grid;
    }

    private void Fill(LinkOwner owner, StreamTuning tuning)
    {
        _projectorRuns.Checked = owner == LinkOwner.Projector;
        _pcRuns.Checked = owner == LinkOwner.ThisPc;
        var t = tuning.Normalized();
        _keyframeBuffer.Value = t.KeyframeBufferMs;
        _keyframeInterval.Value = t.KeyframeIntervalSeconds;
        _pace.Value = (decimal)t.PaceMultiplier;
        _maxDelay.Value = t.MaxDelayMs;
        _projectorBuffer.Value = t.ProjectorBufferMs;
        _picture.SelectedIndex = (int)t.Picture;
    }

    private StreamTuning Tuning() => new(
        (int)_keyframeBuffer.Value,
        (int)_keyframeInterval.Value,
        (double)_pace.Value,
        (int)_maxDelay.Value,
        (int)_projectorBuffer.Value,
        (PictureFit)Math.Max(0, _picture.SelectedIndex));
}
