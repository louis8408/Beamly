namespace Beamly.Application.Negotiation;

/// <summary>Human-readable form of one control message, for logs.</summary>
public static class TranscriptFormatter
{
    public static string Describe(TranscriptEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var arrow = entry.Direction == MessageDirection.SourceToSink ? ">>> PC -> projector" : "<<< projector -> PC";
        return $"{arrow}\n{entry.Message.Serialize().TrimEnd()}";
    }
}
