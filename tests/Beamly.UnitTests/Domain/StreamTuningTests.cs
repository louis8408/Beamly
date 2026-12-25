using Beamly.Domain.Ports;

namespace Beamly.UnitTests.Domain;

public sealed class StreamTuningTests
{
    [Fact]
    public void Defaults_are_the_values_tested_on_the_elfin_flip()
    {
        var tuning = new StreamTuning();

        Assert.Equal(50, tuning.KeyframeBufferMs);
        Assert.Equal(1, tuning.KeyframeIntervalSeconds);
        Assert.Equal(2.0, tuning.PaceMultiplier);
        Assert.Equal(250, tuning.MaxDelayMs);
        Assert.Equal(30, tuning.ProjectorBufferMs);
        Assert.Equal(PictureFit.Fill, tuning.Picture); // tested on the Elfin Flip from a 21:9 screen: full-screen video fills it // measured: the only value where sound is never late and still one frame per packet
    }

    [Fact]
    public void Keeps_the_projector_buffer_within_its_range()
    {
        Assert.Equal(StreamTuning.ProjectorBufferRange.Max, new StreamTuning(ProjectorBufferMs: 10_000).Normalized().ProjectorBufferMs);
        Assert.Equal(StreamTuning.ProjectorBufferRange.Min, new StreamTuning(ProjectorBufferMs: -5).Normalized().ProjectorBufferMs);
    }

    [Fact]
    public void Brings_out_of_range_values_back_into_the_allowed_range()
    {
        var tuning = new StreamTuning(KeyframeBufferMs: 1, KeyframeIntervalSeconds: 99, PaceMultiplier: 0.1, MaxDelayMs: 100_000).Normalized();

        Assert.Equal(StreamTuning.KeyframeBufferRange.Min, tuning.KeyframeBufferMs);
        Assert.Equal(StreamTuning.KeyframeIntervalRange.Max, tuning.KeyframeIntervalSeconds);
        Assert.Equal(StreamTuning.PaceRange.Min, tuning.PaceMultiplier);
        Assert.Equal(StreamTuning.MaxDelayRange.Max, tuning.MaxDelayMs);
    }

    [Fact]
    public void Keeps_values_that_are_in_range() =>
        Assert.Equal(new StreamTuning(100, 2, 3.0, 500, 150), new StreamTuning(100, 2, 3.0, 500, 150).Normalized());
}
