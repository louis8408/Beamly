using System.Globalization;
using Beamly.Application.Casting;
using Beamly.Infrastructure.Streaming;

namespace Beamly.Cli;

public sealed class CliUsageException : Exception
{
    public CliUsageException()
        : base("Invalid arguments.")
    {
    }

    public CliUsageException(string message)
        : base(message)
    {
    }

    public CliUsageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The command line, validated: <c>Beamly.Cli [cast|probe|list] [options]</c>.</summary>
public sealed record CliArguments(
    string Command, string SinkName, TimeSpan Discover, TimeSpan Wait, QualityPreset Quality, int BitrateKbps,
    VideoEncoder Encoder, CaptureMethod Capture, int MonitorIndex, TimeSpan? AutoStop)
{
    private static readonly string[] Commands = ["cast", "probe", "list"];
    private static readonly string[] Options =
        ["--name", "--discover", "--wait", "--res", "--bitrate", "--encoder", "--capture", "--monitor", "--seconds"];

    public static string Usage { get; } = """
        usage: Beamly.Cli [cast|probe|list] [options]
          cast                          stream the screen and sound (default)
          probe                         connect and run the capability exchange only
          list                          list nearby Miracast receivers
          --name "Bedroom Elfin Flip"   receiver to connect to (part of its name is enough)
          --discover 10 --wait 20       seconds to scan / to wait for the receiver
          --res 1080p30|1080p60|720p60|720p30
          --bitrate 8000                kbps (default: the resolution's preset)
          --encoder nvenc|x264  --capture ddagrab|gdigrab  --monitor 0
          --seconds 60                  stop by itself after this long
        """;

    public static CliArguments Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var command = "cast";
        var rest = args.AsSpan();
        if (rest.Length > 0 && !rest[0].StartsWith("--", StringComparison.Ordinal))
        {
            command = rest[0];
            rest = rest[1..];
        }

        if (!Commands.Contains(command))
        {
            throw new CliUsageException($"Unknown command '{command}'.");
        }

        var values = ReadOptions(rest);
        var quality = values.TryGetValue("--res", out var res)
            ? QualityPresets.Find(res) ?? throw Invalid("--res", res)
            : QualityPresets.Default;

        return new CliArguments(
            command,
            values.GetValueOrDefault("--name") ?? "Bedroom Elfin Flip",
            TimeSpan.FromSeconds(Number(values, "--discover", 10)),
            TimeSpan.FromSeconds(Number(values, "--wait", 20)),
            quality,
            (int)Number(values, "--bitrate", quality.BitrateKbps, min: 1),
            Choice(values, "--encoder", VideoEncoder.Nvenc, ("nvenc", VideoEncoder.Nvenc), ("x264", VideoEncoder.X264)),
            Choice(values, "--capture", CaptureMethod.Ddagrab, ("ddagrab", CaptureMethod.Ddagrab), ("gdigrab", CaptureMethod.Gdigrab)),
            (int)Number(values, "--monitor", 0, min: 0),
            values.ContainsKey("--seconds") ? TimeSpan.FromSeconds(Number(values, "--seconds", 0)) : null);
    }

    private static Dictionary<string, string> ReadOptions(ReadOnlySpan<string> args)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i += 2)
        {
            var option = args[i];
            if (!Options.Contains(option))
            {
                throw new CliUsageException($"Unknown option '{option}'.");
            }

            if (i + 1 >= args.Length)
            {
                throw new CliUsageException($"{option} needs a value.");
            }

            values[option] = args[i + 1];
        }

        return values;
    }

    private static double Number(Dictionary<string, string> values, string option, double fallback, double min = 0.0001)
    {
        if (!values.TryGetValue(option, out var text))
        {
            return fallback;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value >= min
            ? value
            : throw Invalid(option, text);
    }

    private static T Choice<T>(Dictionary<string, string> values, string option, T fallback, params (string Name, T Value)[] choices)
    {
        if (!values.TryGetValue(option, out var text))
        {
            return fallback;
        }

        foreach (var (name, value) in choices)
        {
            if (string.Equals(name, text, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        throw Invalid(option, text);
    }

    private static CliUsageException Invalid(string option, string value) => new($"Invalid value '{value}' for {option}.");
}
