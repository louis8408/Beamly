namespace ElfinFlip.Cli;

/// <summary>Reports synchronously, unlike <see cref="Progress{T}"/> which posts to the thread pool.</summary>
internal sealed class SyncProgress(Action<string> report) : IProgress<string>
{
    public void Report(string value) => report(value);
}
