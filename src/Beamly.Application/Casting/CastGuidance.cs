namespace Beamly.Application.Casting;

/// <summary>What went wrong, in plain words, and what the user can try next.</summary>
public sealed record CastHelp(string Title, string Summary, IReadOnlyList<string> Steps, IReadOnlyList<string> FoundReceivers);

/// <summary>What to tell the user after a cast ends.</summary>
public static class CastGuidance
{
    private const string LowerQuality = "Pick a lower quality (right-click the Beamly icon > Quality > 720p, 30 fps) and try again.";
    private const string Report = "If it keeps happening, click Report a problem so we can look into it.";

    /// <summary>Help for a cast that ended, or null when there is nothing to say (the user stopped it).</summary>
    public static CastHelp? HelpFor(CastReport report, string receiverName)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Stage switch
        {
            CastStage.StoppedByUser => null,
            CastStage.SinkNotFound => NotFound(report, receiverName),
            CastStage.SinkDidNotConnect or CastStage.WifiDirectConnectFailed => new(
                $"Found {receiverName}, but couldn't connect",
                "Beamly could see the projector, but it didn't finish connecting.",
                [
                    "Look at the projector: if it asks whether to allow the connection, accept it.",
                    "Leave and reopen the projector's Miracast / Screen Mirroring screen.",
                    "Close VPN apps (such as NordVPN) for now; they can block the direct Wi-Fi link.",
                    "If you use a USB Wi-Fi adapter, unplug it, plug it back in and try again. Otherwise turn Wi-Fi off and on.",
                    Report,
                ],
                []),
            CastStage.NegotiationFailed or CastStage.NoCompatibleFormat or CastStage.PlaybackRejected => new(
                $"{receiverName} didn't accept the picture",
                Detail(report, "The projector connected, but refused the video format Beamly offered."),
                [LowerQuality, "Restart the projector's Miracast screen.", Report],
                []),
            CastStage.StreamFailed => new(
                "The screen capture stopped",
                Detail(report, "Beamly stopped getting pictures of your screen."),
                [
                    "Make sure the screen is on and the PC isn't locked or asleep: Windows sends no pictures while the display is off.",
                    LowerQuality,
                    Report,
                ],
                []),
            CastStage.LinkLost or CastStage.SinkDisconnected => new(
                $"The connection to {receiverName} was lost",
                "The Wi-Fi link to the projector dropped.",
                ["Move the PC closer to the projector, or remove things between them.", LowerQuality, Report],
                []),
            CastStage.StoppedBySink => new(
                $"{receiverName} ended the cast",
                "The projector closed the connection, for example because someone pressed Back or switched input.",
                ["Open the projector's Miracast / Screen Mirroring screen and cast again."],
                []),
            _ => new("Casting stopped", Detail(report, $"Casting stopped ({report.Stage})."), [Report], []),
        };
    }

    public static string ResultLine(CastReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Detail is null ? $"RESULT: {report.Stage}" : $"RESULT: {report.Stage} - {report.Detail}";
    }

    private static CastHelp NotFound(CastReport report, string receiverName)
    {
        var found = report.FoundReceivers ?? [];
        List<string> steps =
        [
            "Turn the projector on and open its Miracast / Screen Mirroring screen (on some models it's called MagicCast or Cast). Stay on that screen.",
            "Make sure Wi-Fi is turned on on this PC. The PC doesn't need to be on the projector's network.",
            "Move the PC closer to the projector, then click Try again.",
        ];
        if (found.Count > 0)
        {
            steps.Add("If your projector is in the list below under another name, click Choose a different projector.");
        }

        return new(
            $"Couldn't find {receiverName}",
            "Beamly searched for about 45 seconds but the projector didn't show up.",
            steps,
            found);
    }

    private static string Detail(CastReport report, string fallback) => report.Detail is null ? fallback : $"{fallback} ({report.Detail})";
}
