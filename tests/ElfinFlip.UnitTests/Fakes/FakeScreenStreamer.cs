using ElfinFlip.Domain.Ports;

namespace ElfinFlip.UnitTests.Fakes;

internal sealed class FakeScreenStreamer(bool crashImmediately = false) : IScreenStreamer
{
    public ScreenStreamRequest? Started { get; private set; }

    public bool Stopped { get; private set; }

    public Task<IScreenCast> StartAsync(ScreenStreamRequest request, CancellationToken cancellationToken)
    {
        Started = request;
        return Task.FromResult<IScreenCast>(new Stream(this, crashImmediately));
    }

    private sealed class Stream(FakeScreenStreamer owner, bool crash) : IScreenCast
    {
        private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Completion => crash ? Task.CompletedTask : _done.Task;

        public string Description => "fake";

        public string? FailureDetail => crash ? "crashed" : null;

        public ValueTask DisposeAsync()
        {
            owner.Stopped = true;
            _done.TrySetResult();
            return ValueTask.CompletedTask;
        }
    }
}
