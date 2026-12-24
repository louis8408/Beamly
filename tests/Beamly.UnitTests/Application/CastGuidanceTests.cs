using Beamly.Application.Casting;

namespace Beamly.UnitTests.Application;

public sealed class CastGuidanceTests
{
    private const string Receiver = "Bedroom Elfin Flip";

    private static CastReport Report(CastStage stage, string? detail = null, params string[] found) => new(stage, detail, null, [], found);

    private static string AllText(CastHelp help) => string.Join("\n", [help.Title, help.Summary, .. help.Steps]);

    [Fact]
    public void Says_nothing_when_the_user_stopped_the_cast() => Assert.Null(CastGuidance.HelpFor(Report(CastStage.StoppedByUser), Receiver));

    [Fact]
    public void When_the_projector_is_not_found_explains_how_to_make_it_visible()
    {
        var help = CastGuidance.HelpFor(Report(CastStage.SinkNotFound), Receiver)!;

        Assert.Equal("Couldn't find Bedroom Elfin Flip", help.Title);
        Assert.Contains(help.Steps, s => s.Contains("Miracast", StringComparison.Ordinal) && s.Contains("Screen Mirroring", StringComparison.Ordinal));
        Assert.Contains(help.Steps, s => s.Contains("Wi-Fi", StringComparison.Ordinal));
        Assert.Empty(help.FoundReceivers);
    }

    [Fact]
    public void When_the_projector_is_not_found_lists_the_receivers_that_were_seen()
    {
        var help = CastGuidance.HelpFor(Report(CastStage.SinkNotFound, null, "75\" Crystal UHD", "Living Room TV"), Receiver)!;

        Assert.Equal(["75\" Crystal UHD", "Living Room TV"], help.FoundReceivers);
        Assert.Contains("Choose a different projector", AllText(help), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CastStage.SinkDidNotConnect)]
    [InlineData(CastStage.WifiDirectConnectFailed)]
    public void When_the_projector_is_found_but_does_not_connect_suggests_accepting_vpn_and_adapter(CastStage stage)
    {
        var help = CastGuidance.HelpFor(Report(stage), Receiver)!;
        var text = AllText(help);

        Assert.Equal("Found Bedroom Elfin Flip, but couldn't connect", help.Title);
        Assert.Contains("accept", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("VPN", text, StringComparison.Ordinal);
        Assert.Contains("unplug", text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(CastStage.NegotiationFailed)]
    [InlineData(CastStage.NoCompatibleFormat)]
    [InlineData(CastStage.PlaybackRejected)]
    public void When_the_projector_refuses_the_picture_suggests_a_lower_quality(CastStage stage)
    {
        var help = CastGuidance.HelpFor(Report(stage), Receiver)!;

        Assert.Contains("720p", AllText(help), StringComparison.Ordinal);
        Assert.Contains("Report a problem", AllText(help), StringComparison.Ordinal);
    }

    [Fact]
    public void When_the_stream_fails_shows_the_detail_and_mentions_the_screen()
    {
        var help = CastGuidance.HelpFor(Report(CastStage.StreamFailed, "The encoder stopped: no frames"), Receiver)!;

        Assert.Contains("The encoder stopped: no frames", help.Summary, StringComparison.Ordinal);
        Assert.Contains("screen is on", AllText(help), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CastStage.LinkLost)]
    [InlineData(CastStage.SinkDisconnected)]
    public void When_the_connection_drops_suggests_moving_closer_and_a_lighter_quality(CastStage stage)
    {
        var help = CastGuidance.HelpFor(Report(stage), Receiver)!;

        Assert.Equal("The connection to Bedroom Elfin Flip was lost", help.Title);
        Assert.Contains("closer", AllText(help), StringComparison.Ordinal);
        Assert.Contains("720p, 30 fps", AllText(help), StringComparison.Ordinal);
    }

    [Fact]
    public void Says_when_the_projector_ended_the_cast() =>
        Assert.Equal("Bedroom Elfin Flip ended the cast", CastGuidance.HelpFor(Report(CastStage.StoppedBySink), Receiver)!.Title);

    [Theory]
    [MemberData(nameof(FailureStages))]
    public void Every_failure_has_a_title_a_summary_and_at_least_one_step(CastStage stage)
    {
        var help = CastGuidance.HelpFor(Report(stage), Receiver)!;

        Assert.False(string.IsNullOrWhiteSpace(help.Title));
        Assert.False(string.IsNullOrWhiteSpace(help.Summary));
        Assert.NotEmpty(help.Steps);
    }

    public static TheoryData<CastStage> FailureStages() =>
        [.. Enum.GetValues<CastStage>().Where(s => s != CastStage.StoppedByUser)];

    [Fact]
    public void Formats_a_one_line_result_with_its_detail()
    {
        Assert.Equal("RESULT: StreamFailed - ffmpeg exited", CastGuidance.ResultLine(Report(CastStage.StreamFailed, "ffmpeg exited")));
        Assert.Equal("RESULT: StoppedByUser", CastGuidance.ResultLine(Report(CastStage.StoppedByUser)));
    }
}
