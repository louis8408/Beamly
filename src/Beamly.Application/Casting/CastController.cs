namespace Beamly.Application.Casting;

public enum CastState
{
    Idle,
    Connecting,
    Casting,
    Stopping,
}

/// <summary>
/// Owns one cast at a time for an interactive front end: start/stop, state changes, and retrying
/// while the projector is not reachable yet. Events fire on background threads.
/// </summary>
public sealed class CastController(CastScreenUseCase useCase, int maxAttempts = 3, TimeSpan? retryDelay = null) : IDisposable
{
    private static readonly CastStage[] Retryable =
        [CastStage.SinkNotFound, CastStage.SinkDidNotConnect, CastStage.WifiDirectConnectFailed];

    private readonly TimeSpan _retryDelay = retryDelay ?? TimeSpan.FromSeconds(3);
    private readonly Lock _gate = new();
    private CancellationTokenSource? _stop;
    private Task<CastReport>? _run;

    public CastState State { get; private set; }

    public event Action<CastState>? StateChanged;

    public event Action<string>? Log;

    public event Action<CastReport>? Finished;

    /// <summary>Each step of each attempt: searching, connecting, negotiating, streaming.</summary>
    public event Action<CastProgress>? Progressed;

    /// <summary>Starts casting in the background; returns false if a cast is already running.</summary>
    public bool Start(CastOptions options)
    {
        lock (_gate)
        {
            if (State != CastState.Idle)
            {
                return false;
            }

            _stop?.Dispose(); // the previous cast has fully finished by now
            _stop = new CancellationTokenSource();
            State = CastState.Connecting;
        }

        StateChanged?.Invoke(CastState.Connecting);
        var token = _stop.Token;
        _run = Task.Run(() => RunAsync(options, token), CancellationToken.None);
        return true;
    }

    /// <summary>Stops the running cast and waits for the session to close; null if nothing was running.</summary>
    public async Task<CastReport?> StopAsync()
    {
        Task<CastReport>? run;
        lock (_gate)
        {
            if (State is CastState.Idle or CastState.Stopping)
            {
                return null;
            }

            State = CastState.Stopping;
            run = _run;
        }

        StateChanged?.Invoke(CastState.Stopping);
        await _stop!.CancelAsync();
        return run is null ? null : await run;
    }

    private async Task<CastReport> RunAsync(CastOptions options, CancellationToken token)
    {
        var report = new CastReport(CastStage.StoppedByUser, null, null, []);
        var progress = new ActionProgress(message => Log?.Invoke(message));
        var attempt = 1;
        var withState = options with
        {
            OnStreaming = () =>
            {
                options.OnStreaming?.Invoke();
                Transition(CastState.Casting, unlessStopping: true);
            },
            OnStep = step =>
            {
                options.OnStep?.Invoke(step);
                Progressed?.Invoke(new CastProgress(step, attempt, maxAttempts));
            },
        };

        try
        {
            for (; attempt <= maxAttempts && !token.IsCancellationRequested; attempt++)
            {
                Progressed?.Invoke(new CastProgress(CastStep.Searching, attempt, maxAttempts));
                report = await useCase.RunAsync(withState, progress, token);
                if (!Retryable.Contains(report.Stage) || attempt == maxAttempts)
                {
                    break;
                }

                Log?.Invoke($"Attempt {attempt}/{maxAttempts}: {report.Stage}. Retrying...");
                await Task.Delay(_retryDelay, token);
            }
        }
        catch (OperationCanceledException)
        {
            // stopped by the user while connecting or waiting to retry: an earlier attempt's failure no longer matters
            report = new CastReport(CastStage.StoppedByUser, null, null, []);
        }
        finally
        {
            Transition(CastState.Idle, unlessStopping: false);
        }

        Finished?.Invoke(report);
        return report;
    }

    public void Dispose() => _stop?.Dispose();

    private void Transition(CastState next, bool unlessStopping)
    {
        lock (_gate)
        {
            if (unlessStopping && State == CastState.Stopping)
            {
                return;
            }

            State = next;
        }

        StateChanged?.Invoke(next);
    }

    private sealed class ActionProgress(Action<string> report) : IProgress<string>
    {
        public void Report(string value) => report(value);
    }
}
