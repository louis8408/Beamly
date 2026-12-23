// Captured with pktmon from "Bedroom Elfin Flip" on 2026-12-23 (Windows Miracast source, MTK LCDTV sink).
// Exact bytes of each RTSP message, in the order they crossed the wire.
namespace ElfinFlip.TestFixtures;

public static class ProjectorCapture
{
    /// <summary>Sent by the source.</summary>
    public const string WindowsM1Request = "OPTIONS * RTSP/1.0\r\nRequire: org.wfa.wfd1.0\r\nCSeq: 1\r\n\r\n";

    /// <summary>Sent by the sink.</summary>
    public const string SinkM1Response = "RTSP/1.0 200 OK\r\nCSeq: 1\r\nDate: Sat, Jan 01 2000 01:06:58 GMT\r\nPublic: org.wfa.wfd1.0, GET_PARAMETER, SET_PARAMETER\r\n\r\n";

    /// <summary>Sent by the sink.</summary>
    public const string SinkM2Request = "OPTIONS * RTSP/1.0\r\nCSeq: 2\r\nRequire: org.wfa.wfd1.0\r\n\r\n";

    /// <summary>Sent by the source.</summary>
    public const string WindowsM2Response = "RTSP/1.0 200 OK\r\nServer: MSMiracastSource/10.00.26100.10248 guid/5DB8907D-9183-0005-4EBB-315E8391DD01\r\nPublic: org.wfa.wfd1.0, SETUP, TEARDOWN, PLAY, PAUSE, GET_PARAMETER, SET_PARAMETER\r\nCSeq: 2\r\n\r\n";

    /// <summary>Sent by the source.</summary>
    public const string WindowsM3Request = "GET_PARAMETER rtsp://localhost/wfd1.0 RTSP/1.0\r\nContent-Length: 647\r\nContent-Type: text/parameters\r\nCSeq: 2\r\n\r\nwfd_video_formats\r\nwfd_audio_codecs\r\nwfd_client_rtp_ports\r\nwfd_display_edid\r\nwfd_connector_type\r\nwfd_uibc_capability\r\nwfd2_rotation_capability\r\nwfd2_video_formats\r\nwfd2_audio_codecs\r\nwfd2_video_stream_control\r\nwfd_idr_request_capability\r\nintel_friendly_name\r\nintel_sink_manufacturer_name\r\nintel_sink_model_name\r\nintel_sink_version\r\nintel_sink_device_URL\r\nmicrosoft_latency_management_capability\r\nmicrosoft_format_change_capability\r\nmicrosoft_diagnostics_capability\r\nmicrosoft_cursor\r\nmicrosoft_rtcp_capability\r\nmicrosoft_video_formats\r\nmicrosoft_max_bitrate\r\nmicrosoft_multiscreen_projection\r\nmicrosoft_audio_mute\r\nmicrosoft_custom_video_formats\r\n";

    /// <summary>Sent by the sink.</summary>
    public const string SinkM3Response = "RTSP/1.0 200 OK\r\nCSeq: 2\r\nContent-Length: 1326\r\nContent-Type: text/parameters\r\n\r\nwfd_audio_codecs: LPCM 00000003 00, AAC 00000007 00\r\nwfd_video_formats: 00 00 02 10 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 02 08 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 02 04 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 02 02 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 02 01 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 01 10 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 01 08 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 01 04 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 01 02 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none, 01 01 0001FFFF 0F3FFFFF 00000FFF 00 0000 0000 13 none none\r\nwfd_display_edid: 0002 00ffffffffffff00368b010001010101010f0103803c22780a0dc9a05747982712484cbfef0001010101010101010101010101010101011d007251d01e206e285500c48e2100001e011d8018711c1620582c2500c48e2100009e000000fc004d544b204c434454560a202020000000fd00314c0f500e000a2020202020200156020323744b84101f051314010211061526097f03117f188301000067030c001000b82d011d00bc52d01e20b8285540c48e2100001e011d80d0721c1620102c2580c48e2100009e8c0ad08a20e02d10103e9600138e210000188c0ad090204031200c405500138e21000018000000000000000000000000000000000000000052\r\nwfd_uibc_capability: none\r\nwfd_connector_type: 07\r\nwfd_client_rtp_ports: RTP/AVP/UDP;unicast 1010 0 mode=play\r\n";
}
