namespace ElfinFlip.Domain.Wfd;

/// <summary>
/// Builds the Wi-Fi Display information element a Miracast source advertises in its Wi-Fi Direct frames.
/// Layout: vendor OUI 50-6F-9A, OUI type 0x0A, then sub-elements (id, 16-bit length, body).
/// </summary>
public static class WfdInformationElement
{
    public const byte OuiType = 0x0A;
    public const ushort DefaultRtspPort = 7236;

    private const byte DeviceInformationSubelementId = 0x00;
    private const ushort SourceSessionAvailable = 0x0010; // device type 00 = source, session availability 01

    public static byte[] WfaOui() => [0x50, 0x6F, 0x9A];

    /// <summary>The IE value (everything after the OUI type) for an available WFD source.</summary>
    public static byte[] CreateSourceDeviceInformation(ushort rtspPort = DefaultRtspPort, ushort maxThroughputMbps = 50) =>
    [
        DeviceInformationSubelementId,
        0x00, 0x06, // sub-element body length
        (byte)(SourceSessionAvailable >> 8), (byte)SourceSessionAvailable,
        (byte)(rtspPort >> 8), (byte)rtspPort,
        (byte)(maxThroughputMbps >> 8), (byte)maxThroughputMbps,
    ];
}
