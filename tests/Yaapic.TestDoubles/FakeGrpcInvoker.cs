using System.Threading.Channels;
using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IGrpcInvoker"/> that hands out one scripted <see cref="FakeGrpcCall"/>.</summary>
public sealed class FakeGrpcInvoker : IGrpcInvoker
{
    /// <summary>Gets the call every successful start returns; the test scripts it.</summary>
    public FakeGrpcCall Call { get; } = new();

    /// <summary>Gets the calls handed out before <see cref="Call"/>, one per start.</summary>
    public Queue<FakeGrpcCall> NextCalls { get; } = new();

    /// <summary>Gets or sets the error the next start throws.</summary>
    public RealtimeConnectException? StartError { get; set; }

    /// <summary>Gets the targets received, in order.</summary>
    public List<GrpcCallTarget> Targets { get; } = [];

    /// <inheritdoc />
    public Task<IGrpcCall> StartAsync(GrpcCallTarget target, CancellationToken ct)
    {
        Targets.Add(target);
        return StartError is { } error ? Task.FromException<IGrpcCall>(error) : Task.FromResult<IGrpcCall>(NextCalls.TryDequeue(out var next) ? next : Call);
    }
}

/// <summary>A scripted <see cref="IGrpcCall"/>: the test pushes responses and a final status, and reads what the client wrote.</summary>
public sealed class FakeGrpcCall : IGrpcCall
{
    private readonly Channel<byte[]?> _incoming = Channel.CreateUnbounded<byte[]?>();

    /// <inheritdoc />
    public GrpcStatus Status { get; private set; } = new(0, string.Empty);

    /// <inheritdoc />
    public IReadOnlyList<KeyValueEntry> Trailers { get; private set; } = [];

    /// <summary>Gets or sets the response headers.</summary>
    public IReadOnlyList<KeyValueEntry> Headers { get; set; } = [];

    /// <summary>Gets or sets a function answering each written message; a non-null result is pushed as a response.</summary>
    public Func<byte[], byte[]?>? Responder { get; set; }

    /// <summary>Gets the messages the client wrote.</summary>
    public List<byte[]> Written { get; } = [];

    /// <summary>Gets a value indicating whether the client ended the request stream.</summary>
    public bool RequestsCompleted { get; private set; }

    /// <summary>Gets a value indicating whether the call was disposed.</summary>
    public bool Disposed { get; private set; }

    /// <summary>Queues a response message.</summary>
    /// <param name="message">The encoded message.</param>
    public void Push(byte[] message) => _incoming.Writer.TryWrite(message);

    /// <summary>Ends the call with a status.</summary>
    /// <param name="status">The final status.</param>
    /// <param name="trailers">The trailers.</param>
    public void Finish(GrpcStatus status, IReadOnlyList<KeyValueEntry>? trailers = null)
    {
        Status = status;
        Trailers = trailers ?? [];
        _incoming.Writer.TryWrite(null);
    }

    /// <inheritdoc />
    public Task WriteAsync(byte[] message, CancellationToken ct)
    {
        Written.Add(message);
        if (Responder?.Invoke(message) is { } reply)
        {
            Push(reply);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task CompleteAsync()
    {
        RequestsCompleted = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<byte[]?> ReadAsync(CancellationToken ct) => await _incoming.Reader.ReadAsync(ct).ConfigureAwait(false);

    /// <inheritdoc />
    public Task<IReadOnlyList<KeyValueEntry>> ResponseHeadersAsync() => Task.FromResult(Headers);

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
