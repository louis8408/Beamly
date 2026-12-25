using Beamly.Domain.Ports;

namespace Beamly.Application.Diagnostics;

/// <summary>A plain-words verdict on the connection, for the diagnostics window.</summary>
public sealed record StreamHealthRating(string Label, string Advice);

public static class StreamHealth
{
    private const double BlipPercent = 0.5;
    private const double PoorPercent = 5;

    public static StreamHealthRating Rate(WifiSendReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.DropPercent >= PoorPercent)
        {
            return new(
                "Poor",
                "The Wi-Fi can't keep up. Plug the USB Wi-Fi adapter into a port at the back of the PC, try the other "
                + "Connection option, or choose a lower quality.");
        }

        if (report.DropPercent >= BlipPercent || report.SendErrors > 0)
        {
            return new("Some packets dropped", "Short hiccups in the Wi-Fi. If the picture breaks up, try a lower quality.");
        }

        return new("Good", "Every packet left on time. Ticks or blocks you still see were lost on the air.");
    }
}
