namespace Beamly.Application.Diagnostics;

/// <summary>The lines logged during the current cast attempt, kept in memory for a problem report.</summary>
public sealed class AttemptLog(int maxLines = 5000)
{
    private readonly List<string> _lines = [];
    private readonly Lock _gate = new();

    public void StartAttempt()
    {
        lock (_gate)
        {
            _lines.Clear();
        }
    }

    public void Add(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r'));
        lock (_gate)
        {
            _lines.AddRange(lines.Take(Math.Max(0, maxLines - _lines.Count)));
        }
    }

    public IReadOnlyList<string> Lines()
    {
        lock (_gate)
        {
            return [.. _lines];
        }
    }
}
