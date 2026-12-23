using ElfinFlip.Domain.Ports;
using ElfinFlip.Domain.Rtsp;

namespace ElfinFlip.Application.Negotiation;

public enum MessageDirection
{
    SourceToSink,
    SinkToSource,
}

public sealed record TranscriptEntry(MessageDirection Direction, RtspMessage Message);

/// <summary>
/// The source's side of one RTSP control connection: numbers our requests, serialises sends,
/// and records every message in both directions.
/// </summary>
public sealed class WfdControlChannel(IRtspConnection connection, Action<TranscriptEntry>? onMessage = null) : IDisposable
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly Lock _transcriptLock = new();
    private readonly List<TranscriptEntry> _transcript = [];
    private int _cseq;

    /// <summary>A snapshot of every message so far, in order.</summary>
    public IReadOnlyList<TranscriptEntry> GetTranscript()
    {
        lock (_transcriptLock)
        {
            return [.. _transcript];
        }
    }

    public void Dispose() => _sendLock.Dispose();

    public int NextCSeq() => Interlocked.Increment(ref _cseq);

    public async Task SendAsync(RtspMessage message, CancellationToken cancellationToken)
    {
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            Record(MessageDirection.SourceToSink, message);
            await connection.SendAsync(message, cancellationToken);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>Next message from the sink; throws <see cref="NegotiationFailedException"/> if it hung up.</summary>
    public async Task<RtspMessage> ReceiveAsync(string waitingFor, CancellationToken cancellationToken)
    {
        var message = await connection.ReceiveAsync(cancellationToken)
            ?? throw new NegotiationFailedException($"Sink closed the connection while waiting for {waitingFor}.");
        Record(MessageDirection.SinkToSource, message);
        return message;
    }

    /// <summary>Waits for the response to our request <paramref name="cseq"/>, answering anything else the sink asks meanwhile.</summary>
    public async Task<RtspMessage> ReceiveResponseAsync(int cseq, string step, CancellationToken cancellationToken)
    {
        while (true)
        {
            var message = await ReceiveAsync(step, cancellationToken);
            if (message.IsResponse && message.CSeq == cseq)
            {
                EnsureOk(message, step);
                return message;
            }

            await AnswerUnexpectedAsync(message, cancellationToken);
        }
    }

    /// <summary>Requests we did not expect (e.g. IDR requests) get a plain 200 so the sink does not time out.</summary>
    public Task AnswerUnexpectedAsync(RtspMessage message, CancellationToken cancellationToken) =>
        message.IsResponse ? Task.CompletedTask : SendAsync(RtspMessage.Response(200, "OK", message.CSeq ?? 0), cancellationToken);

    public static void EnsureOk(RtspMessage response, string step)
    {
        if (response.StatusCode != 200)
        {
            throw new NegotiationFailedException($"Sink answered {step} with '{response.StartLine}'.");
        }
    }

    private void Record(MessageDirection direction, RtspMessage message)
    {
        var entry = new TranscriptEntry(direction, message);
        lock (_transcriptLock)
        {
            _transcript.Add(entry);
        }

        onMessage?.Invoke(entry);
    }
}

/// <summary>Raised when the sink does something that ends the exchange.</summary>
public sealed class NegotiationFailedException : Exception
{
    public NegotiationFailedException()
    {
    }

    public NegotiationFailedException(string message)
        : base(message)
    {
    }

    public NegotiationFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
