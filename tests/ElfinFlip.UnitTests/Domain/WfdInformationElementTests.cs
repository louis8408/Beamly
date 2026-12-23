using ElfinFlip.Domain.Wfd;

namespace ElfinFlip.UnitTests.Domain;

public sealed class WfdInformationElementTests
{
    [Fact]
    public void Describes_an_available_source_on_port_7236()
    {
        var value = WfdInformationElement.CreateSourceDeviceInformation();

        // sub-element 0 (device info), length 6, info 0x0010, port 0x1C44, throughput 50 Mbps
        Assert.Equal(new byte[] { 0x00, 0x00, 0x06, 0x00, 0x10, 0x1C, 0x44, 0x00, 0x32 }, value);
    }

    [Fact]
    public void Uses_the_Wi_Fi_Alliance_OUI()
    {
        Assert.Equal(new byte[] { 0x50, 0x6F, 0x9A }, WfdInformationElement.WfaOui());
        Assert.Equal(0x0A, WfdInformationElement.OuiType);
    }
}
