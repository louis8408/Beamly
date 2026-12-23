using Beamly.Application.Casting;

namespace Beamly.UnitTests.Application;

public sealed class CastGuidanceTests
{
    private static CastReport Report(CastStage stage, string? detail = null) => new(stage, detail, null, []);

    [Fact]
    public void Says_nothing_when_the_user_stopped_the_cast() => Assert.Null(CastGuidance.For(Report(CastStage.StoppedByUser)));

    [Theory]
    [InlineData(CastStage.SinkNotFound)]
    [InlineData(CastStage.SinkDidNotConnect)]
    [InlineData(CastStage.WifiDirectConnectFailed)]
    public void Suggests_the_miracast_screen_and_replugging_the_adapter_when_unreachable(CastStage stage)
    {
        var message = CastGuidance.For(Report(stage));

        Assert.Contains("Miracast screen", message, StringComparison.Ordinal);
        Assert.Contains("replug", message, StringComparison.Ordinal);
        Assert.Contains("Report a problem", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CastStage.LinkLost)]
    [InlineData(CastStage.SinkDisconnected)]
    public void Explains_a_lost_connection(CastStage stage) =>
        Assert.Equal("The connection to the projector was lost.", CastGuidance.For(Report(stage)));

    [Fact]
    public void Says_when_the_projector_ended_the_cast() =>
        Assert.Equal("The projector ended the cast.", CastGuidance.For(Report(CastStage.StoppedBySink)));

    [Fact]
    public void Names_any_other_failure_and_points_to_reporting_it()
    {
        var message = CastGuidance.For(Report(CastStage.StreamFailed, "ffmpeg exited"));

        Assert.Contains("StreamFailed", message, StringComparison.Ordinal);
        Assert.Contains("Report a problem", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Formats_a_one_line_result_with_its_detail()
    {
        Assert.Equal("RESULT: StreamFailed - ffmpeg exited", CastGuidance.ResultLine(Report(CastStage.StreamFailed, "ffmpeg exited")));
        Assert.Equal("RESULT: StoppedByUser", CastGuidance.ResultLine(Report(CastStage.StoppedByUser)));
    }
}
