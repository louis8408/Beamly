using System.Text.RegularExpressions;

namespace Beamly.Application.Diagnostics;

/// <summary>
/// Replaces addresses and other private details in log text before it is shared. Each distinct IP or MAC address
/// gets its own numbered placeholder, so the log still shows which side said what.
/// </summary>
public static partial class LogRedactor
{
    private const int TimeoutMs = 1000;

    public static string Redact(string text, IReadOnlyDictionary<string, string>? privateWords = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        foreach (var (word, placeholder) in privateWords ?? new Dictionary<string, string>())
        {
            if (!string.IsNullOrWhiteSpace(word))
            {
                text = Regex.Replace(text, Regex.Escape(word), placeholder, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(TimeoutMs));
            }
        }

        text = GuidPattern().Replace(text, "<guid>");
        text = Number(MacPattern(), text, "mac", m => m.Value.Replace('-', ':').ToUpperInvariant());
        return Number(Ipv4Pattern(), text, "ip", m => m.Value);
    }

    private static string Number(Regex pattern, string text, string kind, Func<Match, string> key)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        return pattern.Replace(text, match =>
        {
            var k = key(match);
            if (!seen.TryGetValue(k, out var n))
            {
                n = seen.Count + 1;
                seen[k] = n;
            }

            return $"<{kind}{n}>";
        });
    }

    [GeneratedRegex(@"(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?![\d.])", RegexOptions.None, TimeoutMs)]
    private static partial Regex Ipv4Pattern();

    [GeneratedRegex(@"(?<![0-9A-Fa-f:-])[0-9A-Fa-f]{2}([:-])(?:[0-9A-Fa-f]{2}\1){4}[0-9A-Fa-f]{2}(?![0-9A-Fa-f:-])", RegexOptions.None, TimeoutMs)]
    private static partial Regex MacPattern();

    [GeneratedRegex(@"[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}", RegexOptions.None, TimeoutMs)]
    private static partial Regex GuidPattern();
}
