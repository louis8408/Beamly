using Beamly.Application.Diagnostics;

namespace Beamly.UnitTests.Diagnostics;

public sealed class AttemptLogTests
{
    [Fact]
    public void Splits_multi_line_entries_into_lines_without_carriage_returns()
    {
        var log = new AttemptLog();

        log.Add("12:00  <<< projector -> PC\r\nRTSP/1.0 200 OK\r\nCSeq: 1");

        Assert.Equal(["12:00  <<< projector -> PC", "RTSP/1.0 200 OK", "CSeq: 1"], log.Lines());
    }

    [Fact]
    public void Starting_a_new_attempt_forgets_the_previous_one()
    {
        var log = new AttemptLog();
        log.Add("old");

        log.StartAttempt();
        log.Add("new");

        Assert.Equal(["new"], log.Lines());
    }

    [Fact]
    public void Stops_growing_at_its_limit()
    {
        var log = new AttemptLog(maxLines: 3);

        for (var i = 0; i < 10; i++)
        {
            log.Add($"line {i}");
        }

        Assert.Equal(["line 0", "line 1", "line 2"], log.Lines());
    }

    [Fact]
    public async Task Is_safe_to_write_from_several_threads()
    {
        var log = new AttemptLog(maxLines: 100_000);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < 1000; i++)
            {
                log.Add($"{t}:{i}");
            }
        })));

        Assert.Equal(8000, log.Lines().Count);
    }
}
