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
