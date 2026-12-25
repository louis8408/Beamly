using System.Globalization;

namespace Beamly.Domain.Ports;

/// <summary>A periodic report from a running cast, for the log and the diagnostics window.</summary>
public abstract record StreamReport(double Seconds)
{
    /// <summary>One line for the log.</summary>
    public abstract string Describe();
}

/// <summary>What the paced sender handed to the Wi-Fi adapter since the last report.</summary>
public sealed record WifiSendReport(
    double Seconds, long Packets, double Mbps, long DroppedLate, int SendErrors, string? LastSendError, double LongestWaitMs)
    : StreamReport(Seconds)
{
    /// <summary>Share of packets dropped because they waited too long, in percent.</summary>
    public double DropPercent => DroppedLate == 0 ? 0 : 100.0 * DroppedLate / (DroppedLate + Packets);

    public override string Describe()
    {
        var errors = SendErrors == 0 ? "0 send errors" : $"{SendErrors} send errors ({LastSendError})";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Wi-Fi sender, last {Seconds:F0} s: sent {Packets} packets ({Mbps:F1} Mbps), dropped {DroppedLate} late ({DropPercent:F1}%), {errors}, longest wait {LongestWaitMs:F0} ms.");
    }
}

/// <summary>What the sound capture delivered since the last report.</summary>
public sealed record SoundReport(double Seconds, long CapturedMs, long SilenceMs, int Gaps, double LongestWaitMs)
    : StreamReport(Seconds)
{
    public override string Describe() => string.Create(
        CultureInfo.InvariantCulture,
        $"Sound, last {Seconds:F0} s: captured {CapturedMs} ms of sound, added {SilenceMs} ms of silence ({Gaps} gaps while sound was playing), longest wait for Windows {LongestWaitMs:F0} ms.");
}
