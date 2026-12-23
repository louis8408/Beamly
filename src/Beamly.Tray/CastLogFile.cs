using System.Globalization;

namespace Beamly.Tray;

/// <summary>
/// Appends timestamped lines to %LOCALAPPDATA%\Beamly\logs\beamly-yyyyMMdd.log and keeps the current attempt's lines
/// in memory for "Report a problem".
/// </summary>
internal sealed class CastLogFile : IDisposable
{
    private const int MaxAttemptLines = 5000;
    private readonly StreamWriter _writer;
    private readonly List<string> _attempt = [];
    private readonly Lock _gate = new();

    public CastLogFile()
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, $"beamly-{DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
        _writer = new StreamWriter(path, append: true) { AutoFlush = true };
    }

    public static string Folder { get; } = Path.Combine(AppInfo.DataFolder, "logs");

    public void StartAttempt()
    {
        lock (_gate)
        {
            _attempt.Clear();
        }
    }

    public IReadOnlyList<string> AttemptLines()
    {
        lock (_gate)
        {
            return [.. _attempt];
        }
    }

    public void Write(string text)
    {
        var stamped = $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}  {text}";
        lock (_gate)
        {
            _writer.WriteLine(stamped);
            if (_attempt.Count < MaxAttemptLines)
            {
                _attempt.AddRange(stamped.Split('\n').Select(l => l.TrimEnd('\r')));
            }
        }
    }

    public void Dispose() => _writer.Dispose();
}
