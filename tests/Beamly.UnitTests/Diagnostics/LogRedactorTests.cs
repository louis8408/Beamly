using Beamly.Application.Diagnostics;

namespace Beamly.UnitTests.Diagnostics;

public sealed class LogRedactorTests
{
    [Fact]
    public void Replaces_each_ip_address_with_a_stable_placeholder()
    {
        var text = "Linked: PC 192.168.137.1 <-> projector 192.168.137.247\nrtsp://192.168.137.1/wfd1.0 from 192.168.137.247";

        var redacted = LogRedactor.Redact(text);

        Assert.Equal("Linked: PC <ip1> <-> projector <ip2>\nrtsp://<ip1>/wfd1.0 from <ip2>", redacted);
    }

    [Fact]
    public void Replaces_mac_addresses_in_any_common_notation()
    {
        var redacted = LogRedactor.Redact("WiFiDirect#3A:54:39:AB:9B:30 and 32-54-39-ab-9b-30 and again 3a:54:39:ab:9b:30");

        Assert.Equal("WiFiDirect#<mac1> and <mac2> and again <mac1>", redacted);
    }

    [Fact]
    public void Replaces_guids_and_named_private_words_case_insensitively()
    {
        var words = new Dictionary<string, string> { ["louis"] = "<user>", ["DESKTOP-ABC123"] = "<pc>" };

        var redacted = LogRedactor.Redact(
            @"C:\Users\Louis\AppData on desktop-abc123, device {0b8e3c2a-5f1d-4e7a-9c3b-2d4f6a8e1b7c}", words);

        Assert.Equal(@"C:\Users\<user>\AppData on <pc>, device {<guid>}", redacted);
    }

    [Fact]
    public void Leaves_protocol_values_that_merely_look_numeric_alone()
    {
        const string line = "wfd_video_formats: 00 00 02 10 0001FFFF 1FFFFFFF 00000FFF 00 0000 0000 11 none none, level 4.2, 1920x1080";

        Assert.Equal(line, LogRedactor.Redact(line));
    }
}
