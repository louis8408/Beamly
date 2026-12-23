using System.Diagnostics;
using Beamly.Application.Casting;
using Beamly.Application.Connection;
using Beamly.Application.Negotiation;
using Beamly.Domain.Wfd;
using Beamly.Infrastructure.Diagnostics;
using Beamly.Infrastructure.Rtsp;
using Beamly.Infrastructure.Streaming;
using Beamly.Infrastructure.WifiDirect;

namespace Beamly.Tray;

/// <summary>Composition root and UI for the tray app.</summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const string SinkName = "Bedroom Elfin Flip";

    private static readonly (string Label, CeaResolution Resolution, int Kbps)[] Qualities =
    [
        ("1080p, 30 fps", CeaResolution.FullHd1080p30, 8000),
        ("1080p, 60 fps", CeaResolution.FullHd1080p60, 12000),
        ("720p, 60 fps", CeaResolution.Hd720p60, 6000),
        ("720p, 30 fps (weak Wi-Fi)", CeaResolution.Hd720p30, 4000),
    ];

    private readonly CastController _controller;
    private readonly CastLogFile _log = new();
    private readonly TrayIcons _icons = new();
    private readonly AppUpdates _updates = new();
    private readonly FfmpegSetup _ffmpeg = new(new FfmpegPrerequisite());
    private readonly ProblemReporter _reporter = new(new WindowsSystemInfoProvider(), SinkName);
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _castItem;
    private readonly ToolStripMenuItem _qualityMenu;
    private readonly ToolStripMenuItem _updateItem;
    private readonly SynchronizationContext _ui;
    private CastReport? _lastResult;
    private int _quality;
    private bool _exiting;

    public TrayApplicationContext()
    {
        var opener = new SinkSessionOpener(
            new WinRtWfdSourceAdvertiser(), new WinRtWifiDirectSinkFinder(), new WinRtWifiDirectConnector(), new TcpRtspListenerFactory());
        var useCase = new CastScreenUseCase(
            opener, new WfdSourceNegotiator(), new WfdPlaybackNegotiator(), new FfmpegScreenStreamer(new FfmpegStreamerOptions()));
        _controller = new CastController(useCase, maxAttempts: 3);

        _castItem = new ToolStripMenuItem($"Cast to {SinkName}", null, async (_, _) => await ToggleCastAsync())
        {
            Font = new Font(SystemFonts.MenuFont!, FontStyle.Bold),
        };
        _qualityMenu = new ToolStripMenuItem("Quality");
        for (var i = 0; i < Qualities.Length; i++)
        {
            var index = i;
            _qualityMenu.DropDownItems.Add(new ToolStripMenuItem(Qualities[i].Label, null, (_, _) => SelectQuality(index)) { Checked = i == 0 });
        }

        var startup = new ToolStripMenuItem("Start with Windows", null, (s, _) => ToggleStartup((ToolStripMenuItem)s!))
        {
            Checked = StartWithWindows.IsEnabled,
        };
        _updateItem = new ToolStripMenuItem("Check for updates", null, async (_, _) => await OnUpdateClickedAsync())
        {
            Visible = _updates.IsInstalled,
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add(_castItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_qualityMenu);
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
        ShowState(CastState.Idle);
        _log.Write($"Beamly {AppInfo.Version} started.");
        _ = CheckForUpdatesQuietlyAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Visible = false;
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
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

        if (!await _ffmpeg.EnsureInstalledAsync())
        {
            return;
        }

        var (_, resolution, kbps) = Qualities[_quality];
        var options = new CastOptions(
            new SinkConnectionOptions(SinkName, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(20)),
            resolution,
            kbps,
            TimeSpan.FromSeconds(20),
            OnMessage: entry => _log.Write(Describe(entry)));
        _log.StartAttempt();
        _controller.Start(options);
    }

    private void SelectQuality(int index)
    {
        _quality = index;
        for (var i = 0; i < _qualityMenu.DropDownItems.Count; i++)
        {
            ((ToolStripMenuItem)_qualityMenu.DropDownItems[i]).Checked = i == index;
        }
    }

    private static void ToggleStartup(ToolStripMenuItem item)
    {
        if (item.Checked)
        {
            StartWithWindows.Disable();
        }
        else
        {
            StartWithWindows.Enable();
        }

        item.Checked = StartWithWindows.IsEnabled;
    }

    private async Task ReportProblemAsync()
    {
        try
        {
            var file = await _reporter.ReportAsync(_lastResult, _log.AttemptLines());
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
        _tray.Icon = _icons.For(state);
        _tray.Text = state switch
        {
            CastState.Connecting => $"Beamly - connecting to {SinkName}...",
            CastState.Casting => $"Beamly - casting to {SinkName}",
            CastState.Stopping => "Beamly - stopping...",
            _ => "Beamly - not casting",
        };
        _castItem.Text = state switch
        {
            CastState.Idle => $"Cast to {SinkName}",
            CastState.Stopping => "Stopping...",
            _ => "Stop casting",
        };
        _castItem.Enabled = state != CastState.Stopping;
        _qualityMenu.Enabled = state == CastState.Idle;

        if (state == CastState.Casting)
        {
            _tray.ShowBalloonTip(3000, "Beamly", $"Casting to {SinkName}.", ToolTipIcon.Info);
        }
    }

    private void ShowFinished(CastReport report)
    {
        _lastResult = report;
        _log.Write($"RESULT: {report.Stage}{(report.Detail is null ? string.Empty : " - " + report.Detail)}");
        var message = report.Stage switch
        {
            CastStage.StoppedByUser => null,
            CastStage.SinkNotFound or CastStage.SinkDidNotConnect or CastStage.WifiDirectConnectFailed =>
                "Couldn't reach the projector. Put it on its Miracast screen and try again. "
                + "If it still fails, unplug and replug the USB Wi-Fi adapter, or use Report a problem.",
            CastStage.StoppedBySink => "The projector ended the cast.",
            CastStage.LinkLost or CastStage.SinkDisconnected => "The connection to the projector was lost.",
            _ => $"Casting stopped: {report.Stage}. Use Report a problem to tell us about it.",
        };

        if (message is not null && !_exiting)
        {
            _tray.ShowBalloonTip(6000, "Beamly", message, ToolTipIcon.Warning);
        }
    }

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

    private static string Describe(TranscriptEntry entry) =>
        (entry.Direction == MessageDirection.SourceToSink ? ">>> PC -> projector\n" : "<<< projector -> PC\n")
        + entry.Message.Serialize().TrimEnd();
}
