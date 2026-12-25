using Beamly.Domain.Ports;

namespace Beamly.UnitTests.Domain;

public sealed class StreamReportTests
{
    [Fact]
    public void Describes_the_wifi_sender_for_the_log()
    {
        var report = new WifiSendReport(Seconds: 10, Packets: 7900, Mbps: 8.4, DroppedLate: 200, SendErrors: 0, LastSendError: null, LongestWaitMs: 73);

        Assert.Equal(
            "Wi-Fi sender, last 10 s: sent 7900 packets (8.4 Mbps), dropped 200 late (2.5%), 0 send errors, longest wait 73 ms.",
            report.Describe());
    }

    [Fact]
    public void Names_the_last_send_error()
    {
        var report = new WifiSendReport(10, 10, 0.1, 0, SendErrors: 3, LastSendError: "NoBufferSpaceAvailable", LongestWaitMs: 5);

        Assert.Contains("3 send errors (NoBufferSpaceAvailable)", report.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void Drop_rate_is_zero_when_nothing_was_sent_or_dropped() =>
        Assert.Equal(0, new WifiSendReport(10, 0, 0, 0, 0, null, 0).DropPercent);

    [Fact]
    public void Describes_the_sound_capture_for_the_log() =>
        Assert.Equal(
            "Sound, last 10 s: captured 9980 ms of sound, added 40 ms of silence (2 gaps while sound was playing), longest wait for Windows 55 ms.",
            new SoundReport(Seconds: 10, CapturedMs: 9980, SilenceMs: 40, Gaps: 2, LongestWaitMs: 55).Describe());
}
