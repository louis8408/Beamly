using Beamly.Infrastructure.Diagnostics;
using Beamly.Infrastructure.Streaming;

namespace Beamly.IntegrationTests;

public sealed class SystemInfoTests
{
    // Trimmed real output of `netsh wlan show drivers` from the maintainer's PC.
    private const string NetshOutput = """

        Interface name: Wi-Fi

            Driver                    : TP-Link Wireless MU-MIMO USB Adapter
            Vendor                    : Realtek Semiconductor Corp.
            Provider                  : Realtek Semiconductor Corp.
            Date                      : 2024/05/14
            Version                   : 1030.48.0510.2024
            Radio types supported     : 802.11b 802.11g 802.11n 802.11a 802.11ac
            Hosted network supported  : No
            Authentication and cipher supported in infrastructure mode:
                                        Open            None
                                        WPA2-Personal   CCMP
            Wireless Display Supported: Yes (Graphics Driver: Yes, Wi-Fi Driver: Yes)

        Interface name: Wi-Fi 2

            Driver                    : Intel(R) Wi-Fi 6E AX211 160MHz
            Vendor                    : Intel Corporation
            Wireless Display Supported: No (Graphics Driver: Yes, Wi-Fi Driver: No)
        """;

    [Fact]
    public void Parses_every_adapter_from_netsh_output()
    {
        var adapters = NetshDriversParser.Parse(NetshOutput);

        Assert.Equal(2, adapters.Count);
        Assert.Equal("TP-Link Wireless MU-MIMO USB Adapter", adapters[0].Name);
        Assert.Equal("Realtek Semiconductor Corp.", adapters[0].Vendor);
        Assert.Equal("Yes (Graphics Driver: Yes, Wi-Fi Driver: Yes)", adapters[0].WirelessDisplay);
        Assert.Equal("Intel(R) Wi-Fi 6E AX211 160MHz", adapters[1].Name);
        Assert.StartsWith("No", adapters[1].WirelessDisplay, StringComparison.Ordinal);
    }

    [Fact]
    public void Returns_no_adapters_when_wifi_is_absent()
    {
        Assert.Empty(NetshDriversParser.Parse("There is no wireless interface on the system.\r\n"));
    }

    [Theory]
    [InlineData(26300, "25H2", 1, "Windows 11 25H2 (build 26300.1)")]
    [InlineData(19045, "22H2", 5371, "Windows 10 22H2 (build 19045.5371)")]
    public void Names_the_windows_release_from_its_build_number(int build, string displayVersion, int revision, string expected)
    {
        Assert.Equal(expected, WindowsSystemInfoProvider.DescribeWindows(build, displayVersion, revision));
    }

    [Fact]
    [Trait("Category", "Desktop")]
    public async Task Captures_this_pcs_windows_version_and_graphics()
    {
        var snapshot = await new WindowsSystemInfoProvider().CaptureAsync(CancellationToken.None);

        Assert.StartsWith("Windows 1", snapshot.WindowsVersion, StringComparison.Ordinal);
        Assert.NotEmpty(snapshot.Gpus);
    }

    [Fact]
    [Trait("Category", "Desktop")]
    public void Reports_ffmpeg_as_installed_on_a_dev_machine() => Assert.True(new FfmpegPrerequisite().IsInstalled);
}
