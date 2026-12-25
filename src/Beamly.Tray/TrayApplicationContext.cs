using System.Diagnostics;
using Beamly.Application.Casting;
using Beamly.Application.Connection;
using Beamly.Application.Negotiation;
using Beamly.Domain.Ports;
using Beamly.Infrastructure.Diagnostics;
using Beamly.Infrastructure.Rtsp;
using Beamly.Infrastructure.Settings;
using Beamly.Infrastructure.Startup;
using Beamly.Infrastructure.Streaming;
using Beamly.Infrastructure.WifiDirect;

namespace Beamly.Tray;

/// <summary>Composition root and UI for the tray app.</summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const int MaxAttempts = 3;

    private readonly CastController _controller;
    private readonly ReceiverScanner _scanner = new(new WinRtWfdSourceAdvertiser(), new WinRtWifiDirectSinkFinder());
    private readonly JsonUserSettingsStore _settingsStore = new(Path.Combine(AppInfo.DataFolder, "settings.json"));
    private readonly CastStatusForm _status = new();
    private readonly AdvancedSettingsForm _advanced = new();
    private readonly CastLogFile _log = new();
    private readonly TrayIcons _icons = new();
    private readonly AppUpdates _updates = new();
    private readonly FfmpegSetup _ffmpeg = new(new FfmpegPrerequisite());
    private readonly ProblemReporter _reporter = new(new WindowsSystemInfoProvider());
    private readonly RegistryStartupRegistration _startup = new();
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _castItem;
    private readonly ToolStripMenuItem _qualityMenu;
    private readonly ToolStripMenuItem _ownerMenu;
    private readonly ToolStripMenuItem _chooseItem;
    private readonly ToolStripMenuItem _updateItem;
    private readonly SynchronizationContext _ui;
    private CastReport? _lastResult;
    private UserSettings _settings;
    private int _quality;
    private bool _exiting;
    private bool _picking;

    public TrayApplicationContext()
    {
        var opener = new SinkSessionOpener(
            new WinRtWfdSourceAdvertiser(), new WinRtWifiDirectSinkFinder(), new WinRtWifiDirectConnector(Path.Combine(AppInfo.DataFolder, "pairings.json")), new TcpRtspListenerFactory());
        var useCase = new CastScreenUseCase(
            opener, new WfdSourceNegotiator(), new WfdPlaybackNegotiator(), new FfmpegScreenStreamer(new FfmpegStreamerOptions(Diagnostics: OnStreamReport)));
        _controller = new CastController(useCase, MaxAttempts);
        _settings = _settingsStore.Load();
        var savedQuality = _settings.QualityKey is null ? null : QualityPresets.Find(_settings.QualityKey);
        _quality = savedQuality is null ? 0 : QualityPresets.All.ToList().IndexOf(savedQuality);

        _castItem = new ToolStripMenuItem("Cast", null, async (_, _) => await ToggleCastAsync())
        {
            Font = new Font(SystemFonts.MenuFont!, FontStyle.Bold),
        };
        _chooseItem = new ToolStripMenuItem("Choose projector...", null, async (_, _) => await ChooseReceiverAsync(castAfterwards: false));
        _qualityMenu = new ToolStripMenuItem("Quality");
        for (var i = 0; i < QualityPresets.All.Count; i++)
        {
            var index = i;
            _qualityMenu.DropDownItems.Add(
                new ToolStripMenuItem(QualityPresets.All[i].Label, null, (_, _) => SelectQuality(index)) { Checked = i == _quality });
        }

        _ownerMenu = new ToolStripMenuItem("Connection");
        _ownerMenu.DropDownItems.Add(new ToolStripMenuItem("Projector runs it (recommended)", null, (_, _) => SelectOwner(LinkOwner.Projector)) { Tag = LinkOwner.Projector });
        _ownerMenu.DropDownItems.Add(new ToolStripMenuItem("This PC runs it", null, (_, _) => SelectOwner(LinkOwner.ThisPc)) { Tag = LinkOwner.ThisPc });
        _ownerMenu.ToolTipText = "Which side runs the Wi-Fi Direct connection and picks its channel. Try the other one if the picture breaks up.";
        CheckOwner();

        var startup = new ToolStripMenuItem("Start with Windows", null, (s, _) => ToggleStartup((ToolStripMenuItem)s!))
        {
            Checked = _startup.IsEnabled,
        };
        _updateItem = new ToolStripMenuItem("Check for updates", null, async (_, _) => await OnUpdateClickedAsync())
        {
            Visible = _updates.IsInstalled,
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add(_castItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_chooseItem);
        menu.Items.Add(_qualityMenu);
        menu.Items.Add(_ownerMenu);
        menu.Items.Add(new ToolStripMenuItem("Advanced settings...", null, (_, _) => _advanced.Present(Owner, _settings.Tuning ?? new StreamTuning())));
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Report a problem...", null, async (_, _) => await ReportProblemAsync()));
        menu.Items.Add(new ToolStripMenuItem("Open logs folder", null, (_, _) => OpenFolder(CastLogFile.Folder)));
        menu.Items.Add(_updateItem);
        menu.Items.Add(new ToolStripMenuItem($"About Beamly {AppInfo.Version}", null, (_, _) => OpenUrl(AppInfo.RepositoryUrl)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, async (_, _) => await ExitAsync()));

        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += async (_, _) => await ToggleCastAsync();

        _controller.StateChanged += state => _ui.Post(_ => ShowState(state), null);
        _controller.Log += _log.Write;
        _controller.Finished += report => _ui.Post(_ => ShowFinished(report), null);
        _controller.Progressed += progress => _ui.Post(_ => ShowProgress(progress), null);
        _status.CancelRequested += async () => await _controller.StopAsync();
        _status.RetryRequested += async () => await StartCastAsync();
        _status.ChooseReceiverRequested += async () => await ChooseReceiverAsync(castAfterwards: true);
        _status.ReportRequested += async () => await ReportProblemAsync();
        _ = _advanced.Handle; // so diagnostics arrive even before the window is first opened
        _advanced.Saved += SaveAdvanced;
        _advanced.OpenLogsRequested += () => OpenFolder(CastLogFile.Folder);
        ShowState(CastState.Idle);
        _log.Write($"Beamly {AppInfo.Version} started.");
        _ = CheckForUpdatesQuietlyAsync();

        if (Receiver is null)
        {
            // first run: nothing to cast to yet, so help the user pick their projector straight away
            _ui.Post(async _ => await ChooseReceiverAsync(castAfterwards: false), null);
        }
    }

    private string? Receiver => _settings.ReceiverName;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Visible = false;
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
            _status.Dispose();
            _advanced.Dispose();
            _icons.Dispose();
            _controller.Dispose();
            _log.Dispose();
        }

        base.Dispose(disposing);
    }

    private async Task ToggleCastAsync()
    {
        if (_controller.State != CastState.Idle)
        {
            await _controller.StopAsync();
            return;
        }

        await StartCastAsync();
    }

    private async Task StartCastAsync()
    {
        if (_controller.State != CastState.Idle)
        {
            return;
        }

        if (Receiver is null)
        {
            await ChooseReceiverAsync(castAfterwards: true);
            return;
        }

        if (!await _ffmpeg.EnsureInstalledAsync())
        {
            return;
        }

        var receiver = Receiver;
        var quality = QualityPresets.All[_quality];
        var searching = new CastProgress(CastStep.Searching, 1, MaxAttempts);
        _status.ShowProgress(receiver, CastProgressText.Describe(searching, receiver), CastProgressText.Tip(searching), bringToFront: true);
        var options = new CastOptions(
            new SinkConnectionOptions(receiver, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(20), Owner: Owner),
            quality.Resolution,
            quality.BitrateKbps,
            TimeSpan.FromSeconds(20),
            OnMessage: entry => _log.Write(TranscriptFormatter.Describe(entry)),
            Tuning: _settings.Tuning);
        _log.StartAttempt();
        _advanced.BeginCast();
        _log.Write($"{(Owner == LinkOwner.Projector ? "Connection run by the projector" : "Connection run by this PC")}; {_settings.Tuning ?? new StreamTuning()}.");
        _controller.Start(options);
    }

    private async Task ChooseReceiverAsync(bool castAfterwards)
    {
        if (_picking || _controller.State != CastState.Idle)
        {
            return;
        }

        _picking = true;
        _status.Hide();
        string? chosen;
        try
        {
            using var picker = new ReceiverPickerForm(_scanner, Receiver);
            chosen = await picker.ShowDialogAsync() == DialogResult.OK ? picker.ChosenReceiver : null;
        }
        finally
        {
            _picking = false;
        }

        if (chosen is null)
        {
            return;
        }

        SaveSettings(_settings with { ReceiverName = chosen });
        _log.Write($"Projector chosen: {chosen}");
        ShowState(_controller.State);
        if (castAfterwards)
        {
            await StartCastAsync();
        }
        else
        {
            _tray.ShowBalloonTip(5000, "Beamly", $"Ready. Double-click the Beamly icon to cast to {chosen}.", ToolTipIcon.Info);
        }
    }

    private void SaveSettings(UserSettings settings)
    {
        _settings = settings;
        try
        {
            _settingsStore.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Write($"Could not save settings: {ex.Message}");
        }
    }

    private void SelectQuality(int index)
    {
        _quality = index;
        SaveSettings(_settings with { QualityKey = QualityPresets.All[index].Key });
        for (var i = 0; i < _qualityMenu.DropDownItems.Count; i++)
        {
            ((ToolStripMenuItem)_qualityMenu.DropDownItems[i]).Checked = i == index;
        }
    }

    private LinkOwner Owner => _settings.ConnectionOwner ?? LinkOwner.Projector;

    private void OnStreamReport(StreamReport report)
    {
        _log.Write(report.Describe());
        _advanced.ShowReport(report);
    }

    private void SaveAdvanced(LinkOwner owner, StreamTuning tuning)
    {
        SaveSettings(_settings with { ConnectionOwner = owner, Tuning = tuning });
        CheckOwner();
        _log.Write($"Advanced settings saved: {owner}, {tuning}.");
    }

    private void SelectOwner(LinkOwner owner)
    {
        SaveSettings(_settings with { ConnectionOwner = owner });
        CheckOwner();
    }

    private void CheckOwner()
    {
        foreach (ToolStripMenuItem item in _ownerMenu.DropDownItems)
        {
            item.Checked = (LinkOwner)item.Tag! == Owner;
        }
    }

    private void ToggleStartup(ToolStripMenuItem item)
    {
        if (item.Checked)
        {
            _startup.Disable();
        }
        else
        {
            _startup.Enable(Environment.ProcessPath!);
        }

        item.Checked = _startup.IsEnabled;
    }

    private async Task ReportProblemAsync()
    {
        try
        {
            var file = await _reporter.ReportAsync(Receiver, _lastResult, _log.AttemptLines());
            _log.Write($"Problem report saved: {file}");
            _tray.ShowBalloonTip(
                8000,
                "Beamly",
                "Your browser opened a report form with the details filled in. Add your projector's model, then submit. "
                + "The full report file is selected in Explorer if you want to attach it.",
                ToolTipIcon.Info);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _log.Write($"Could not create the problem report: {ex.Message}");
            _tray.ShowBalloonTip(6000, "Beamly", $"Couldn't create the report: {ex.Message}", ToolTipIcon.Error);
        }
    }

    private async Task CheckForUpdatesQuietlyAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(30));
        await CheckForUpdatesAsync(announceNone: false);
    }

    private async Task OnUpdateClickedAsync()
    {
        if (_updates.PendingVersion is not null)
        {
            if (_controller.State != CastState.Idle)
            {
                await _controller.StopAsync();
            }

            _updates.InstallAndRestart();
            return;
        }

        await CheckForUpdatesAsync(announceNone: true);
    }

    private async Task CheckForUpdatesAsync(bool announceNone)
    {
        try
        {
            var version = await _updates.CheckAndDownloadAsync();
            if (version is not null)
            {
                _updateItem.Text = $"Install update {version} and restart";
                _tray.ShowBalloonTip(6000, "Beamly", $"Beamly {version} is ready. Right-click the icon to install it.", ToolTipIcon.Info);
            }
            else if (announceNone)
            {
                _tray.ShowBalloonTip(3000, "Beamly", "You have the latest version.", ToolTipIcon.Info);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or TaskCanceledException)
        {
            _log.Write($"Update check failed: {ex.Message}");
            if (announceNone)
            {
                _tray.ShowBalloonTip(4000, "Beamly", "Couldn't check for updates right now.", ToolTipIcon.Warning);
            }
        }
    }

    private void ShowState(CastState state)
    {
        var receiver = Receiver ?? "your projector";
        _tray.Icon = _icons.For(state);
        _tray.Text = Truncate(state switch
        {
            CastState.Connecting => $"Beamly - connecting to {receiver}...",
            CastState.Casting => $"Beamly - casting to {receiver}",
            CastState.Stopping => "Beamly - stopping...",
            _ when Receiver is null => "Beamly - right-click to choose your projector",
            _ => $"Beamly - double-click to cast to {receiver}",
        });
        _castItem.Text = state switch
        {
            CastState.Idle when Receiver is null => "Cast...",
            CastState.Idle => $"Cast to {Receiver}",
            CastState.Stopping => "Stopping...",
            _ => "Stop casting",
        };
        _castItem.Enabled = state != CastState.Stopping;
        _qualityMenu.Enabled = state == CastState.Idle;
        _ownerMenu.Enabled = state == CastState.Idle;
        _chooseItem.Enabled = state == CastState.Idle;

        if (state == CastState.Casting)
        {
            _tray.ShowBalloonTip(3000, "Beamly", $"Casting to {receiver}.", ToolTipIcon.Info);
        }
    }

    private void ShowProgress(CastProgress progress)
    {
        if (Receiver is null || _controller.State is CastState.Idle or CastState.Stopping)
        {
            return;
        }

        if (progress.Step == CastStep.Streaming)
        {
            _status.Hide();
            return;
        }

        _status.ShowProgress(Receiver, CastProgressText.Describe(progress, Receiver), CastProgressText.Tip(progress), bringToFront: false);
    }

    private void ShowFinished(CastReport report)
    {
        _lastResult = report;
        _log.Write(CastGuidance.ResultLine(report));
        var help = CastGuidance.HelpFor(report, Receiver ?? "the projector");

        if (help is null || _exiting)
        {
            _status.Hide();
            return;
        }

        _status.ShowHelp(help);
    }

    private static string Truncate(string text) => text.Length <= 127 ? text : text[..124] + "...";

    private async Task ExitAsync()
    {
        _exiting = true;
        _castItem.Enabled = false;
        try
        {
            await _controller.StopAsync().WaitAsync(TimeSpan.FromSeconds(8));
        }
        catch (TimeoutException)
        {
            // exit anyway; the ffmpeg process tree is killed when the controller is disposed
        }

        ExitThread();
    }

    private static void OpenFolder(string folder)
    {
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
    }

    private static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
}
