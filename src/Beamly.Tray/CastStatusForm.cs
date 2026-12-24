using Beamly.Application.Casting;

namespace Beamly.Tray;

/// <summary>
/// Shows what a cast is doing while it connects, and what to do when it fails.
/// Closing the window only hides it; the cast carries on.
/// </summary>
internal sealed class CastStatusForm : Form
{
    private readonly Label _title = Ui.Heading(string.Empty);
    private readonly Label _summary = Ui.Text(string.Empty);
    private readonly Label _steps = Ui.Text(string.Empty);
    private readonly Label _found = Ui.Text(string.Empty);
    private readonly ProgressBar _busy = new() { Style = ProgressBarStyle.Marquee, Dock = DockStyle.Fill, Height = 14, Margin = new Padding(0, 4, 0, 12) };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true };
    private readonly Button _retry = new() { Text = "Try again", AutoSize = true };
    private readonly Button _choose = new() { Text = "Choose a different projector", AutoSize = true };
    private readonly Button _report = new() { Text = "Report a problem", AutoSize = true };
    private readonly Button _close = new() { Text = "Close", AutoSize = true };

    public CastStatusForm()
    {
        Ui.StyleDialog(this, "Beamly");
        _cancel.Click += (_, _) => CancelRequested?.Invoke();
        _retry.Click += (_, _) => RetryRequested?.Invoke();
        _choose.Click += (_, _) => ChooseReceiverRequested?.Invoke();
        _report.Click += (_, _) => ReportRequested?.Invoke();
        _close.Click += (_, _) => Hide();
        Ui.Layout(this, _title, _summary, _busy, _steps, _found, Ui.Row(FlowDirection.RightToLeft, _close, _cancel, _retry, _choose, _report));
    }

    public event Action? CancelRequested;

    public event Action? RetryRequested;

    public event Action? ChooseReceiverRequested;

    public event Action? ReportRequested;

    /// <param name="bringToFront">Show the window even if the user closed it; otherwise only update it.</param>
    public void ShowProgress(string receiverName, string text, bool bringToFront)
    {
        _title.Text = $"Casting to {receiverName}";
        _summary.Text = text;
        _steps.Text = "Keep the projector on its Miracast / Screen Mirroring screen. You can close this window; Beamly keeps going.";
        SetMode(busy: true);
        _found.Visible = false;
        if (bringToFront)
        {
            Present();
        }
    }

    public void ShowHelp(CastHelp help)
    {
        ArgumentNullException.ThrowIfNull(help);
        _title.Text = help.Title;
        _summary.Text = help.Summary;
        _steps.Text = "What to try:\n" + string.Join("\n", help.Steps.Select((s, i) => $"{i + 1}. {s}"));
        _found.Text = "Beamly could see:\n" + string.Join("\n", help.FoundReceivers.Select(r => $"  - {r}"));
        _found.Visible = help.FoundReceivers.Count > 0;
        SetMode(busy: false);
        Present();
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

    private void SetMode(bool busy)
    {
        _busy.Visible = busy;
        _cancel.Visible = busy;
        _retry.Visible = !busy;
        _choose.Visible = !busy;
        _report.Visible = !busy;
        CancelButton = busy ? null : _close;
        AcceptButton = busy ? null : _retry;
    }

    private void Present()
    {
        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Activate();
    }
}
