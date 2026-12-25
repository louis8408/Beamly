namespace Beamly.Application.Casting;

public enum CastStep
{
    Searching,
    Connecting,
    Negotiating,
    Streaming,
}

/// <summary>Where a cast has got to, and which of the controller's attempts it is.</summary>
public sealed record CastProgress(CastStep Step, int Attempt, int MaxAttempts);

/// <summary>Plain-language text for a cast's progress.</summary>
public static class CastProgressText
{
    public static string Describe(CastProgress progress, string receiverName)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return progress.Step switch
        {
            CastStep.Searching when progress.Attempt > 1 =>
                $"Looking for {receiverName}... (try {progress.Attempt} of {progress.MaxAttempts})",
            CastStep.Searching => $"Looking for {receiverName}...",
            CastStep.Connecting => $"Found {receiverName}. Connecting...",
            CastStep.Negotiating => "Connected. Setting up the picture...",
            _ => $"Casting to {receiverName}.",
        };
    }

    /// <summary>
    /// What to tell the user under the progress line: while connecting, keep the projector ready; while casting, how
    /// to get browser video to show (with hardware acceleration on, Chrome, Edge and Firefox send protected video
    /// straight to the graphics card, where screen capture only sees black).
    /// </summary>
    public static string Tip(CastProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return progress.Step == CastStep.Streaming
            ? "Video in a browser shows black on the projector? Turn off hardware acceleration and restart the browser:\n"
                + "  - Chrome: Settings > System > Use graphics acceleration when available\n"
                + "  - Edge: Settings > System and performance > Use graphics acceleration when available\n"
                + "  - Firefox: Settings > General > Performance > untick Use recommended performance settings, then Use hardware acceleration when available\n\n"
                + "You can close this window; the cast carries on."
            : "Keep the projector on its Miracast / Screen Mirroring screen. You can close this window; Beamly keeps going.";
    }
}
