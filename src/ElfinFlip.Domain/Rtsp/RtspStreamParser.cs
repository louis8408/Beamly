using System.Globalization;
using System.Text;

namespace ElfinFlip.Domain.Rtsp;

/// <summary>
/// Incrementally reassembles RTSP messages from a TCP byte stream, honouring Content-Length bodies.
/// Accepts CRLF (per spec) and bare LF line endings (seen on some sinks).
/// </summary>
public sealed class RtspStreamParser
{
    private readonly List<byte> _buffer = [];

    public void Append(ReadOnlySpan<byte> bytes) => _buffer.AddRange(bytes);

    public bool TryRead(out RtspMessage? message)
    {
        message = null;
        var text = Encoding.Latin1.GetString([.. _buffer]);
        var (headerEnd, separatorLength) = FindHeaderEnd(text);
        if (headerEnd < 0)
        {
            return false;
        }

        var lines = text[..headerEnd].Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var headers = lines.Skip(1).Select(ParseHeader).ToList();
        var contentLength = ContentLength(headers);
        var bodyStart = headerEnd + separatorLength;
        if (text.Length - bodyStart < contentLength)
        {
            return false;
        }

        message = RtspMessage.Create(lines[0], headers, text.Substring(bodyStart, contentLength));
        _buffer.RemoveRange(0, bodyStart + contentLength); // Latin-1: one char per byte
        return true;
    }

    private static (int Index, int Length) FindHeaderEnd(string text)
    {
        var crlf = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        var lf = text.IndexOf("\n\n", StringComparison.Ordinal);
        if (crlf >= 0 && (lf < 0 || crlf <= lf))
        {
            return (crlf, 4);
        }

        return lf >= 0 ? (lf, 2) : (-1, 0);
    }

    private static KeyValuePair<string, string> ParseHeader(string line)
    {
        var colon = line.IndexOf(':', StringComparison.Ordinal);
        return colon < 0
            ? new(line.Trim(), string.Empty)
            : new(line[..colon].Trim(), line[(colon + 1)..].Trim());
    }

    private static int ContentLength(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var value = headers.FirstOrDefault(h => string.Equals(h.Key, "Content-Length", StringComparison.OrdinalIgnoreCase)).Value;
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var length) ? length : 0;
    }
}
