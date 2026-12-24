using System.Runtime.InteropServices;
using Beamly.Application.Connection;
using Beamly.Domain.Ports;

namespace Beamly.Tray;

/// <summary>Keeps searching for receivers and lets the user pick the one to cast to.</summary>
internal sealed class ReceiverPickerForm : Form
{
    private static readonly TimeSpan ScanLength = TimeSpan.FromSeconds(5);

    private readonly ReceiverScanner _scanner;
    private readonly string? _current;
    private readonly ListBox _list;
    private readonly Label _status;
    private readonly Button _use;
    private readonly SortedSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _closing = new();

    public ReceiverPickerForm(ReceiverScanner scanner, string? current)
    {
        _scanner = scanner;
        _current = current;
        Ui.StyleDialog(this, "Beamly - choose your projector");

        _list = new ListBox { Dock = DockStyle.Fill, Height = 150, IntegralHeight = false, Margin = new Padding(0, 8, 0, 8) };
        _list.SelectedIndexChanged += (_, _) => _use!.Enabled = _list.SelectedItem is not null;
        _list.DoubleClick += (_, _) => Choose();
        _status = Ui.Text("Searching...");
        var busy = new ProgressBar { Style = ProgressBarStyle.Marquee, Width = 120, Height = 12, Margin = new Padding(0, 4, 0, 0) };
        _use = new Button { Text = "Use this one", AutoSize = true, Enabled = false };
        _use.Click += (_, _) => Choose();
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        AcceptButton = _use;
        CancelButton = cancel;

        var statusRow = Ui.Row(FlowDirection.LeftToRight, busy, _status);
        Ui.Layout(
            this,
            Ui.Heading("Choose your projector or TV"),
            Ui.Text(
                "1. Turn the projector on and open its Miracast / Screen Mirroring screen "
                + "(on some models it's called MagicCast or Cast).\n"
                + "2. Wait a few seconds: it appears in the list below.\n"
                + "3. Select it and click Use this one. Beamly remembers it for next time."),
            _list,
            statusRow,
            Ui.Row(FlowDirection.RightToLeft, cancel, _use));

        Shown += async (_, _) => await ScanUntilClosedAsync();
    }

    public string? ChosenReceiver { get; private set; }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _closing.Cancel();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _closing.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Choose()
    {
        if (_list.SelectedItem is string name)
        {
            ChosenReceiver = name;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    private async Task ScanUntilClosedAsync()
    {
        Activate();
        while (!_closing.IsCancellationRequested)
        {
            try
            {
                var found = await _scanner.ScanAsync(ScanLength, _closing.Token);
                ShowFound(found);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is COMException or WifiDirectException or InvalidOperationException or UnauthorizedAccessException)
            {
                _status.Text = $"Couldn't search: {ex.Message} Check that Wi-Fi is turned on. Trying again...";
                await Task.Delay(TimeSpan.FromSeconds(3), CancellationToken.None);
            }
        }
    }

    private void ShowFound(IReadOnlyList<string> found)
    {
        if (IsDisposed)
        {
            return;
        }

        var selected = _list.SelectedItem as string;
        _names.UnionWith(found);
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var name in _names)
        {
            _list.Items.Add(name);
        }

        _list.EndUpdate();

        var keep = selected ?? _names.FirstOrDefault(n => _current is not null && n.Contains(_current, StringComparison.OrdinalIgnoreCase));
        if (keep is not null)
        {
            _list.SelectedItem = keep;
        }

        _status.Text = _names.Count == 0
            ? "Searching... Nothing found yet. Is the projector on its Miracast screen?"
            : $"Searching... Found {_names.Count}. Not in the list? Keep the projector on its Miracast screen and wait.";
    }
}
