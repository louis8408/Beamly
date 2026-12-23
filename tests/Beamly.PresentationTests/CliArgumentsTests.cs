using Beamly.Application.Casting;
using Beamly.Cli;
using Beamly.Infrastructure.Streaming;

namespace Beamly.PresentationTests;

public sealed class CliArgumentsTests
{
    [Fact]
    public void Casts_to_the_default_projector_with_default_settings_when_given_nothing()
    {
        var parsed = CliArguments.Parse([]);

        Assert.Equal("cast", parsed.Command);
        Assert.Equal("Bedroom Elfin Flip", parsed.SinkName);
        Assert.Equal(TimeSpan.FromSeconds(10), parsed.Discover);
        Assert.Equal(TimeSpan.FromSeconds(20), parsed.Wait);
        Assert.Equal(QualityPresets.Default, parsed.Quality);
        Assert.Equal(8000, parsed.BitrateKbps);
        Assert.Equal(VideoEncoder.Nvenc, parsed.Encoder);
        Assert.Equal(CaptureMethod.Ddagrab, parsed.Capture);
        Assert.Equal(0, parsed.MonitorIndex);
        Assert.Null(parsed.AutoStop);
    }

    [Fact]
    public void Reads_every_option()
    {
        var parsed = CliArguments.Parse(
        [
            "probe", "--name", "Living Room TV", "--discover", "5", "--wait", "30", "--res", "720p60", "--bitrate", "5000",
            "--encoder", "x264", "--capture", "gdigrab", "--monitor", "1", "--seconds", "90",
        ]);

        Assert.Equal("probe", parsed.Command);
        Assert.Equal("Living Room TV", parsed.SinkName);
        Assert.Equal(TimeSpan.FromSeconds(5), parsed.Discover);
        Assert.Equal(TimeSpan.FromSeconds(30), parsed.Wait);
        Assert.Equal("720p60", parsed.Quality.Key);
        Assert.Equal(5000, parsed.BitrateKbps);
        Assert.Equal(VideoEncoder.X264, parsed.Encoder);
        Assert.Equal(CaptureMethod.Gdigrab, parsed.Capture);
        Assert.Equal(1, parsed.MonitorIndex);
        Assert.Equal(TimeSpan.FromSeconds(90), parsed.AutoStop);
    }

    [Fact]
    public void Uses_the_presets_bitrate_unless_one_is_given()
    {
        Assert.Equal(12000, CliArguments.Parse(["--res", "1080p60"]).BitrateKbps);
    }

    [Fact]
    public void Accepts_decimal_seconds_regardless_of_the_pcs_language()
    {
        Assert.Equal(TimeSpan.FromSeconds(2.5), CliArguments.Parse(["list", "--discover", "2.5"]).Discover);
    }

    [Theory]
    [InlineData("--discover", "ten", "--discover")]
    [InlineData("--res", "4k", "--res")]
    [InlineData("--encoder", "vp9", "--encoder")]
    [InlineData("--capture", "obs", "--capture")]
    [InlineData("--monitor", "-1", "--monitor")]
    [InlineData("--bitrate", "0", "--bitrate")]
    public void Rejects_invalid_values_with_a_message_naming_the_option(string option, string value, string expected)
    {
        var error = Assert.Throws<CliUsageException>(() => CliArguments.Parse([option, value]));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_an_option_without_a_value()
    {
        var error = Assert.Throws<CliUsageException>(() => CliArguments.Parse(["cast", "--name"]));

        Assert.Contains("--name", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("stream")]
    public void Treats_unknown_commands_as_a_request_for_usage(string command)
    {
        Assert.Throws<CliUsageException>(() => CliArguments.Parse([command]));
    }

    [Fact]
    public void Usage_lists_every_command_and_option()
    {
        foreach (var word in new[] { "cast", "probe", "list", "--name", "--discover", "--wait", "--res", "--bitrate", "--encoder", "--capture", "--monitor", "--seconds" })
        {
            Assert.Contains(word, CliArguments.Usage, StringComparison.Ordinal);
        }
    }
}
