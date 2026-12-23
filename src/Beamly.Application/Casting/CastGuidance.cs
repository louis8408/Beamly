namespace Beamly.Application.Casting;

/// <summary>What to tell the user after a cast ends.</summary>
public static class CastGuidance
{
    /// <summary>A short explanation and next step, or null when there is nothing to say.</summary>
    public static string? For(CastReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Stage switch
        {
            CastStage.StoppedByUser => null,
            CastStage.SinkNotFound or CastStage.SinkDidNotConnect or CastStage.WifiDirectConnectFailed =>
                "Couldn't reach the projector. Put it on its Miracast screen and try again. "
                + "If it still fails, unplug and replug the USB Wi-Fi adapter, or use Report a problem.",
            CastStage.StoppedBySink => "The projector ended the cast.",
            CastStage.LinkLost or CastStage.SinkDisconnected => "The connection to the projector was lost.",
            _ => $"Casting stopped: {report.Stage}. Use Report a problem to tell us about it.",
        };
    }

    public static string ResultLine(CastReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Detail is null ? $"RESULT: {report.Stage}" : $"RESULT: {report.Stage} - {report.Detail}";
    }
}
