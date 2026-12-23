namespace ElfinFlip.Domain.Wfd;

/// <summary>Reads and writes the <c>text/parameters</c> bodies used by GET_PARAMETER / SET_PARAMETER.</summary>
public static class WfdParameterList
{
    public static IReadOnlyDictionary<string, string> Parse(string body)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in body.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
            {
                result[line] = string.Empty;
            }
            else
            {
                result[line[..colon].Trim()] = line[(colon + 1)..].Trim();
            }
        }

        return result;
    }

    public static string FormatNames(IEnumerable<string> names) => string.Concat(names.Select(n => n + "\r\n"));

    public static string FormatValues(IEnumerable<KeyValuePair<string, string>> values) =>
        string.Concat(values.Select(v => $"{v.Key}: {v.Value}\r\n"));
}
