using System.Globalization;
using System.Text;

namespace ElfinFlip.Domain.Rtsp;

/// <summary>A single RTSP request or response as exchanged on the Wi-Fi Display control channel.</summary>
public sealed class RtspMessage
{
    public const string Version = "RTSP/1.0";
    public const string WfdRequire = "org.wfa.wfd1.0";
    public const string ParametersContentType = "text/parameters";

    private readonly List<KeyValuePair<string, string>> _headers;

    private RtspMessage(string startLine, IEnumerable<KeyValuePair<string, string>> headers, string body)
    {
        StartLine = startLine;
        _headers = [.. headers];
        Body = body;
    }

    public string StartLine { get; }

    public IReadOnlyList<KeyValuePair<string, string>> Headers => _headers;

    public string Body { get; }

    public bool IsResponse => StartLine.StartsWith(Version + " ", StringComparison.Ordinal);

    public string? Method => IsResponse ? null : StartLine.Split(' ', 2)[0];

    public int? StatusCode =>
        IsResponse && int.TryParse(StartLine.Split(' ')[1], NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            ? code
            : null;

    public int? CSeq =>
        int.TryParse(GetHeader("CSeq"), NumberStyles.None, CultureInfo.InvariantCulture, out var cseq) ? cseq : null;

    public string? GetHeader(string name) =>
        _headers.Find(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)).Value;

    public static RtspMessage Create(string startLine, IEnumerable<KeyValuePair<string, string>> headers, string body) =>
        new(startLine, headers, body);

    public static RtspMessage Request(
        string method,
        string uri,
        int cseq,
        IEnumerable<KeyValuePair<string, string>>? headers = null,
        string body = "",
        string contentType = ParametersContentType)
    {
        var all = new List<KeyValuePair<string, string>> { new("CSeq", cseq.ToString(CultureInfo.InvariantCulture)) };
        all.AddRange(headers ?? []);
        if (body.Length > 0)
        {
            all.Add(new("Content-Type", contentType));
            all.Add(new("Content-Length", Encoding.Latin1.GetByteCount(body).ToString(CultureInfo.InvariantCulture)));
        }

        return new RtspMessage($"{method} {uri} {Version}", all, body);
    }

    public static RtspMessage Response(
        int statusCode,
        string reason,
        int cseq,
        IEnumerable<KeyValuePair<string, string>>? headers = null)
    {
        var all = new List<KeyValuePair<string, string>> { new("CSeq", cseq.ToString(CultureInfo.InvariantCulture)) };
        all.AddRange(headers ?? []);
        return new RtspMessage($"{Version} {statusCode.ToString(CultureInfo.InvariantCulture)} {reason}", all, string.Empty);
    }

    /// <summary>Renders the message in wire format (CRLF line endings, Latin-1 body).</summary>
    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.Append(StartLine).Append("\r\n");
        foreach (var (name, value) in _headers)
        {
            sb.Append(name).Append(": ").Append(value).Append("\r\n");
        }

        sb.Append("\r\n").Append(Body);
        return sb.ToString();
    }

    public byte[] ToBytes() => Encoding.Latin1.GetBytes(Serialize());

    public override string ToString() => Serialize();
}
