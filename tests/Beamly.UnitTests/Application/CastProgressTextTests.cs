using Beamly.Application.Casting;

namespace Beamly.UnitTests.Application;

public sealed class CastProgressTextTests
{
    private const string Receiver = "Bedroom Elfin Flip";

    [Fact]
    public void First_search_names_the_receiver() =>
        Assert.Equal("Looking for Bedroom Elfin Flip...", CastProgressText.Describe(new CastProgress(CastStep.Searching, 1, 3), Receiver));

    [Fact]
    public void Later_searches_show_which_try_it_is() =>
        Assert.Equal(
            "Looking for Bedroom Elfin Flip... (try 2 of 3)",
            CastProgressText.Describe(new CastProgress(CastStep.Searching, 2, 3), Receiver));

    [Theory]
    [InlineData(CastStep.Connecting, "Found Bedroom Elfin Flip. Connecting...")]
    [InlineData(CastStep.Negotiating, "Connected. Setting up the picture...")]
    [InlineData(CastStep.Streaming, "Casting to Bedroom Elfin Flip.")]
    public void Describes_each_step(CastStep step, string expected) =>
        Assert.Equal(expected, CastProgressText.Describe(new CastProgress(step, 1, 3), Receiver));
}

public sealed class CastTipsTests
{
    [Fact]
    public void While_casting_explains_how_to_get_browser_video_to_show()
    {
        var tip = CastProgressText.Tip(new CastProgress(CastStep.Streaming, 1, 3));

        Assert.Contains("hardware acceleration", tip, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Chrome", tip, StringComparison.Ordinal);
        Assert.Contains("Edge", tip, StringComparison.Ordinal);
        Assert.Contains("Firefox", tip, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(CastStep.Searching)]
    [InlineData(CastStep.Connecting)]
    [InlineData(CastStep.Negotiating)]
    public void While_connecting_asks_to_keep_the_projector_on_its_cast_screen(CastStep step) =>
        Assert.Contains("Miracast", CastProgressText.Tip(new CastProgress(step, 1, 3)), StringComparison.Ordinal);
}
