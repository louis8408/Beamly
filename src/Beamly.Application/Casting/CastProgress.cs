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
}
