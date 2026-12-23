using System.Globalization;

namespace ElfinFlip.Domain.Wfd;

/// <summary>What a Miracast sink reported in its M3 (GET_PARAMETER) response.</summary>
public sealed record WfdSinkCapabilities(
    IReadOnlyDictionary<string, string> Raw,
    IReadOnlyList<H264Codec> VideoCodecs,
    IReadOnlyList<WfdAudioCodec> AudioCodecs,
    int? RtpPort,
    bool SupportsUibc,
    string? ContentProtection,
    bool HasDisplayEdid)
{
    private const string None = "none";
    private const int CodecFieldCount = 11; // profile level CEA VESA HH latency min-slice slice-enc frame-rate max-h max-v

    public static WfdSinkCapabilities FromParameters(IReadOnlyDictionary<string, string> parameters) =>
        new(
            parameters,
            ParseVideo(Value(parameters, "wfd_video_formats")),
            ParseAudio(Value(parameters, "wfd_audio_codecs")),
            ParseRtpPort(Value(parameters, "wfd_client_rtp_ports")),
            Value(parameters, "wfd_uibc_capability") is not null,
            Value(parameters, "wfd_content_protection"),
            Value(parameters, "wfd_display_edid") is not null);

    /// <summary>The value, or null when absent, empty or "none".</summary>
    private static string? Value(IReadOnlyDictionary<string, string> parameters, string name) =>
        parameters.TryGetValue(name, out var v) && v.Length > 0 && !v.Equals(None, StringComparison.OrdinalIgnoreCase) ? v : null;

    private static List<H264Codec> ParseVideo(string? value)
    {
        if (value is null)
        {
            return [];
        }

        var codecs = new List<H264Codec>();
        foreach (var entry in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = entry.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // The first entry is prefixed with "native" and "preferred-display-mode-supported".
            var codec = fields.Length > CodecFieldCount ? fields[^CodecFieldCount..] : fields;
            if (codec.Length == CodecFieldCount)
            {
                codecs.Add(new H264Codec(Hex8(codec[0]), Hex8(codec[1]), Hex32(codec[2]), Hex32(codec[3]), Hex32(codec[4])));
            }
        }

        return codecs;
    }

    private static List<WfdAudioCodec> ParseAudio(string? value) =>
        value is null
            ? []
            : [.. value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(e => e.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Where(f => f.Length == 3)
                .Select(f => new WfdAudioCodec(f[0], Hex32(f[1]), Hex8(f[2])))];

    private static int? ParseRtpPort(string? value)
    {
        // e.g. "RTP/AVP/UDP;unicast 1010 0 mode=play"
        var fields = value?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return fields is { Length: >= 2 } && int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            ? port
            : null;
    }

    private static byte Hex8(string s) => byte.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static uint Hex32(string s) => uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
