using System.Globalization;

namespace ElfinFlip.Tray;

/// <summary>Appends timestamped lines to %LOCALAPPDATA%\ElfinFlip\logs\elfinflip-yyyyMMdd.log.</summary>
internal sealed class CastLogFile : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly Lock _gate = new();

    public CastLogFile()
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, $"elfinflip-{DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
        _writer = new StreamWriter(path, append: true) { AutoFlush = true };
    }

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ElfinFlip", "logs");

    public void Write(string line)
    {
        lock (_gate)
        {
            _writer.WriteLine($"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}  {line}");
        }
    }

    public void Dispose() => _writer.Dispose();
}
