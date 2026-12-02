using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Calls;

/// <summary>Runs one gRPC call of any kind: encodes, sends, reads, decodes, logs and reports the final status (ADR 0027).</summary>
/// <param name="invoker">The byte-level invoker.</param>
/// <param name="log">The message log.</param>
/// <param name="time">The clock.</param>
public sealed class GrpcSession(IGrpcInvoker invoker, MessageLog log, TimeProvider time) : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private IGrpcCall? _call;
    private ProtoMethod? _method;
    private CancellationTokenSource? _cts;
    private Task _loop = Task.CompletedTask;
    private bool _calling;
    private bool _canSend;
    private int _sent;

    /// <summary>Raised after <see cref="IsCalling"/> or <see cref="CanSend"/> changed.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised once when a call ended, with its result.</summary>
    public event EventHandler<GrpcCallResult>? Completed;

    /// <summary>Gets a value indicating whether a call is running.</summary>
    public bool IsCalling
    {
        get
        {
            lock (_gate)
            {
                return _calling;
            }
        }
    }

    /// <summary>Gets a value indicating whether the request stream of a client or bidi call is open.</summary>
    public bool CanSend
    {
        get
        {
            lock (_gate)
            {
                return _canSend;
            }
        }
    }

    /// <summary>Starts a call.</summary>
    /// <param name="target">The resolved target.</param>
    /// <param name="method">The method to call.</param>
    /// <param name="messageJson">The first request message as JSON; may be blank for client and bidi streams.</param>
    /// <param name="deadline">The deadline, or null when the request timeout is 0.</param>
    /// <param name="ct">The cancellation token for the start only.</param>
    /// <returns>An error message when nothing was started, else null.</returns>
    public async Task<string?> StartAsync(ProtocolTarget target, ProtoMethod method, string messageJson, TimeSpan? deadline, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(method);
        var streamsRequests = method.ClientStreaming;
        byte[]? first = null;
        if (!streamsRequests || !string.IsNullOrWhiteSpace(messageJson))
        {
            var encoded = ProtoJsonEncoder.Encode(method.Input, messageJson);
            if (encoded.Error is not null)
            {
                return encoded.Error;
            }

            first = encoded.Bytes;
        }

        lock (_gate)
        {
            if (_calling)
            {
                return Strings.GrpcBusy;
            }

            _calling = true;
            _sent = 0;
        }

        var metadata = GrpcMetadata.From(target.Headers, out var skipped);
        foreach (var key in skipped)
        {
            log.AddSystem(Strings.GrpcMetadataSkipped(key));
        }

        if (target.Unresolved.Count > 0)
        {
            log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", target.Unresolved)));
        }

        var slash = method.FullName.IndexOf('/', StringComparison.Ordinal);
        var callTarget = new GrpcCallTarget(target.Url, method.FullName[..slash], method.Name, method.Kind, metadata, deadline);
        var started = time.GetTimestamp();
        var cts = new CancellationTokenSource();
        IGrpcCall call;
        try
        {
            call = await invoker.StartAsync(callTarget, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is RealtimeConnectException or OperationCanceledException)
        {
            cts.Dispose();
            lock (_gate)
            {
                _calling = false;
            }

            return Strings.RealtimeConnectFailed(e.Message);
        }

        lock (_gate)
        {
            _call = call;
            _method = method;
            _cts = cts;
            _canSend = streamsRequests;
        }

        // Read before the loop starts: a fast call ends and disposes the source before the first write.
        var token = cts.Token;
        StateChanged?.Invoke(this, EventArgs.Empty);
        // The read loop starts first so a slow first write cannot hold back the responses.
        _loop = Task.Run(() => ReadLoopAsync(call, method, started, token), CancellationToken.None);
        if (first is not null)
        {
            await WriteAsync(call, first, messageJson, token).ConfigureAwait(false);
        }

        if (!streamsRequests)
        {
            await CompleteRequestsAsync(call).ConfigureAwait(false);
        }

        return null;
    }

    /// <summary>Sends a further request message on a client or bidi stream.</summary>
    /// <param name="messageJson">The message as JSON.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>An error message when nothing was sent, else null.</returns>
    public async Task<string?> SendAsync(string messageJson, CancellationToken ct)
    {
        IGrpcCall? call;
        ProtoMethod? method;
        lock (_gate)
        {
            (call, method) = _canSend ? (_call, _method) : (null, null);
        }

        if (call is null || method is null)
        {
            return Strings.GrpcNotStreaming;
        }

        var encoded = ProtoJsonEncoder.Encode(method.Input, messageJson);
        return encoded.Error ?? await WriteAsync(call, encoded.Bytes!, messageJson, ct).ConfigureAwait(false);
    }

    /// <summary>Ends the request stream of a client or bidi call.</summary>
    /// <returns>A task that completes when the stream is ended.</returns>
    public async Task EndStreamAsync()
    {
        IGrpcCall? call;
        lock (_gate)
        {
            call = _canSend ? _call : null;
        }

        if (call is not null)
        {
            await CompleteRequestsAsync(call).ConfigureAwait(false);
        }
    }

    /// <summary>Cancels the running call; its status becomes <c>CANCELLED</c>.</summary>
    /// <returns>A task that completes when the call ended.</returns>
    public async Task CancelAsync()
    {
        CancellationTokenSource? cts;
        lock (_gate)
        {
            cts = _calling ? _cts : null;
        }

        if (cts is null)
        {
            return;
        }

        try
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The call ended in the meantime.
        }

        await _loop.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await CancelAsync().ConfigureAwait(false);

    private async Task<string?> WriteAsync(IGrpcCall call, byte[] bytes, string json, CancellationToken ct)
    {
        try
        {
            await call.WriteAsync(bytes, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or OperationCanceledException)
        {
            // The read loop reports the final status of a broken call.
            return Strings.RealtimeConnectionLost(e.Message);
        }

        log.AddText(MessageDirection.Sent, $"#{Interlocked.Increment(ref _sent)}", json);
        return null;
    }

    private async Task CompleteRequestsAsync(IGrpcCall call)
    {
        lock (_gate)
        {
            _canSend = false;
        }

        try
        {
            await call.CompleteAsync().ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            // The read loop reports the final status of a broken call.
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task ReadLoopAsync(IGrpcCall call, ProtoMethod method, long started, CancellationToken ct)
    {
        string? responseJson = null;
        long responseBytes = 0;
        var received = 0;
        GrpcStatus? failure = null;
        try
        {
            while (await call.ReadAsync(ct).ConfigureAwait(false) is { } bytes)
            {
                received++;
                responseBytes += bytes.Length;
                var decoded = ProtoJsonDecoder.Decode(method.Output, bytes);
                var label = method.ServerStreaming ? $"#{received}" : string.Empty;
                if (decoded.Json is { } json)
                {
                    responseJson = json;
                    log.AddText(MessageDirection.Received, label, json);
                }
                else
                {
                    log.AddSystem(Strings.GrpcDecodeFailed(decoded.Error));
                    log.AddBinary(MessageDirection.Received, label, bytes);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            failure = new GrpcStatus(1, string.Empty);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            failure = new GrpcStatus(14, e.Message);
        }

        var status = failure ?? call.Status;
        IReadOnlyList<KeyValueEntry> headers = [];
        try
        {
            // A cancelled call may never receive headers, so waiting for them would hang.
            headers = ct.IsCancellationRequested ? [] : await call.ResponseHeadersAsync().ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or OperationCanceledException)
        {
            // No headers arrived.
        }

        var elapsed = time.GetElapsedTime(started);
        var result = new GrpcCallResult(status, headers, call.Trailers, elapsed, method.ServerStreaming ? null : responseJson, responseBytes);
        log.AddSystem(status.Detail.Length == 0
            ? Strings.GrpcStatus(status.Name, status.Code)
            : Strings.GrpcStatusDetail(status.Name, status.Code, status.Detail));
        log.AddSystem(Strings.GrpcFinished((long)elapsed.TotalMilliseconds));
        CancellationTokenSource? cts;
        lock (_gate)
        {
            cts = _cts;
            _cts = null;
            _call = null;
            _calling = false;
            _canSend = false;
        }

        await call.DisposeAsync().ConfigureAwait(false);
        cts?.Dispose();
        StateChanged?.Invoke(this, EventArgs.Empty);
        Completed?.Invoke(this, result);
    }
}
