using System.Diagnostics;
using ElfinFlip.Application.Casting;
using ElfinFlip.Application.Connection;
using ElfinFlip.Application.Negotiation;
using ElfinFlip.Domain.Wfd;
using ElfinFlip.Infrastructure.Rtsp;
using ElfinFlip.Infrastructure.Streaming;
using ElfinFlip.Infrastructure.WifiDirect;

namespace ElfinFlip.Tray;

/// <summary>Composition root and UI for the tray app: an icon with Cast / Stop and a quality menu.</summary>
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
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _castItem;
    private readonly ToolStripMenuItem _qualityMenu;
    private readonly SynchronizationContext _ui;
    private int _quality;
    private bool _exiting;

    public TrayApplicationContext()
    {
        var opener = new SinkSessionOpener(
            new WinRtWfdSourceAdvertiser(), new WinRtWifiDirectSinkFinder(), new WinRtWifiDirectConnector(), new TcpRtspListenerFactory());
        var useCase = new CastScreenUseCase(
            opener, new WfdSourceNegotiator(), new WfdPlaybackNegotiator(), new FfmpegScreenStreamer(new FfmpegStreamerOptions()));
        _controller = new CastController(useCase, maxAttempts: 3);

        _castItem = new ToolStripMenuItem($"Cast to {SinkName}", null, (_, _) => ToggleCast()) { Font = new Font(SystemFonts.MenuFont!, FontStyle.Bold) };
        _qualityMenu = new ToolStripMenuItem("Quality");
        for (var i = 0; i < Qualities.Length; i++)
        {
            var index = i;
            _qualityMenu.DropDownItems.Add(new ToolStripMenuItem(Qualities[i].Label, null, (_, _) => SelectQuality(index)) { Checked = i == 0 });
        }

        var menu = new ContextMenuStrip();
        menu.Items.Add(_castItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_qualityMenu);
        menu.Items.Add(new ToolStripMenuItem("Open logs folder", null, (_, _) => OpenLogs()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, async (_, _) => await ExitAsync()));

        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => ToggleCast();

        _controller.StateChanged += state => _ui.Post(_ => ShowState(state), null);
        _controller.Log += _log.Write;
        _controller.Finished += report => _ui.Post(_ => ShowFinished(report), null);
        ShowState(CastState.Idle);
        _log.Write("ElfinFlip tray started.");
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

    private void ToggleCast()
    {
        if (_controller.State == CastState.Idle)
        {
            var (_, resolution, kbps) = Qualities[_quality];
            var options = new CastOptions(
                new SinkConnectionOptions(SinkName, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(20)),
                resolution,
                kbps,
                TimeSpan.FromSeconds(20),
                OnMessage: entry => _log.Write(Describe(entry)));
            _controller.Start(options);
        }
        else
        {
            _ = _controller.StopAsync();
        }
    }

    private void SelectQuality(int index)
    {
        _quality = index;
        for (var i = 0; i < _qualityMenu.DropDownItems.Count; i++)
        {
            ((ToolStripMenuItem)_qualityMenu.DropDownItems[i]).Checked = i == index;
        }
    }

    private void ShowState(CastState state)
    {
        _tray.Icon = _icons.For(state);
        _tray.Text = state switch
        {
            CastState.Connecting => $"ElfinFlip - connecting to {SinkName}...",
            CastState.Casting => $"ElfinFlip - casting to {SinkName}",
            CastState.Stopping => "ElfinFlip - stopping...",
            _ => "ElfinFlip - not casting",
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
            _tray.ShowBalloonTip(3000, "ElfinFlip", $"Casting to {SinkName}.", ToolTipIcon.Info);
        }
    }

    private void ShowFinished(CastReport report)
    {
        _log.Write($"RESULT: {report.Stage}{(report.Detail is null ? string.Empty : " - " + report.Detail)}");
        var message = report.Stage switch
        {
            CastStage.StoppedByUser => null,
            CastStage.SinkNotFound or CastStage.SinkDidNotConnect or CastStage.WifiDirectConnectFailed =>
                "Couldn't reach the projector. Put it on its Miracast screen and try again. "
                + "If it still fails, unplug and replug the USB Wi-Fi adapter.",
            CastStage.StoppedBySink => "The projector ended the cast.",
            CastStage.LinkLost or CastStage.SinkDisconnected => "The connection to the projector was lost.",
            _ => $"Casting stopped: {report.Stage}. {report.Detail}",
        };

        if (message is not null && !_exiting)
        {
            _tray.ShowBalloonTip(6000, "ElfinFlip", message, ToolTipIcon.Warning);
        }
    }

    private async Task ExitAsync()
    {
        _exiting = true;
        _castItem.Enabled = false;
        await Task.WhenAny(_controller.StopAsync(), Task.Delay(TimeSpan.FromSeconds(8)));
        ExitThread();
    }

    private static void OpenLogs()
    {
        Directory.CreateDirectory(CastLogFile.Folder);
        Process.Start(new ProcessStartInfo(CastLogFile.Folder) { UseShellExecute = true })?.Dispose();
    }

    private static string Describe(TranscriptEntry entry) =>
        (entry.Direction == MessageDirection.SourceToSink ? ">>> PC -> projector\n" : "<<< projector -> PC\n")
        + entry.Message.Serialize().TrimEnd();
}
