using System.Globalization;
using Beamly.Application.Diagnostics;

namespace Beamly.Tray;

/// <summary>
/// Appends timestamped lines to %LOCALAPPDATA%\Beamly\logs\beamly-yyyyMMdd.log and keeps the current attempt's lines
/// in memory for "Report a problem".
/// </summary>
internal sealed class CastLogFile : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly AttemptLog _attempt = new();
    private readonly Lock _gate = new();

    public CastLogFile()
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, $"beamly-{DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
        _writer = new StreamWriter(path, append: true) { AutoFlush = true };
    }

    public static string Folder { get; } = Path.Combine(AppInfo.DataFolder, "logs");

    public void StartAttempt() => _attempt.StartAttempt();

    public IReadOnlyList<string> AttemptLines() => _attempt.Lines();

    public void Write(string text)
    {
        var stamped = $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}  {text}";
        lock (_gate)
        {
            _writer.WriteLine(stamped);
        }

        _attempt.Add(stamped);
    }

    public void Dispose() => _writer.Dispose();
}
