using System.Globalization;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime.Sse;

/// <summary>A server-sent events session: opens the stream, logs each event and stops (ADR 0026).</summary>
/// <param name="connector">The connector.</param>
/// <param name="log">The message log.</param>
/// <param name="time">The clock.</param>
public sealed class SseSession(ISseConnector connector, MessageLog log, TimeProvider time) : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private ISseStream? _stream;
    private CancellationTokenSource? _loopCts;
    private Task _loop = Task.CompletedTask;
    private SessionState _state;
    private bool _ending;
    private string _lastEventId = string.Empty;

    /// <summary>Raised after <see cref="State"/> changed.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Gets the connection state.</summary>
    public SessionState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    /// <summary>Gets the last event id received; it is kept across connects of the same session.</summary>
    public string LastEventId
    {
        get
        {
            lock (_gate)
            {
                return _lastEventId;
            }
        }
    }

    /// <summary>Connects; ignored unless the session is disconnected.</summary>
    /// <param name="target">The resolved target.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the connection attempt ended.</returns>
    public async Task ConnectAsync(ProtocolTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        string lastEventId;
        lock (_gate)
        {
            if (_state != SessionState.Disconnected)
            {
                return;
            }

            _state = SessionState.Connecting;
            _ending = false;
            lastEventId = _lastEventId;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        if (target.Unresolved.Count > 0)
        {
            log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", target.Unresolved)));
        }

        var started = time.GetTimestamp();
        ISseStream stream;
        try
        {
            stream = await connector.OpenAsync(new(target.Url, target.Headers, target.ConnectTimeout, lastEventId), ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is RealtimeConnectException or OperationCanceledException)
        {
            log.AddSystem(Strings.RealtimeConnectFailed(e.Message));
            if (e is RealtimeConnectException { BodyExcerpt: { Length: > 0 } excerpt })
            {
                log.AddSystem(excerpt);
            }

            SetState(SessionState.Disconnected);
            return;
        }

        log.AddSystem(Strings.RealtimeConnected(target.Url, (long)time.GetElapsedTime(started).TotalMilliseconds));
        var cts = new CancellationTokenSource();
        lock (_gate)
        {
            _stream = stream;
            _loopCts = cts;
            _state = SessionState.Connected;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        _loop = Task.Run(() => ReadLoopAsync(stream, lastEventId, cts.Token), CancellationToken.None);
    }

    /// <summary>Stops reading, closes the stream and logs "Disconnected".</summary>
    /// <returns>A task that completes when the session is disconnected.</returns>
    public async Task DisconnectAsync()
    {
        lock (_gate)
        {
            if (_state != SessionState.Connected || _ending)
            {
                return;
            }

            _ending = true;
            _state = SessionState.Disconnecting;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        await TearDownAsync().ConfigureAwait(false);
        log.AddSystem(Strings.RealtimeDisconnected);
        SetState(SessionState.Disconnected);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _ending = true;
        }

        await TearDownAsync().ConfigureAwait(false);
        lock (_gate)
        {
            _state = SessionState.Disconnected;
        }
    }

    private async Task ReadLoopAsync(ISseStream stream, string lastEventId, CancellationToken ct)
    {
        var reader = new SseReader { LastEventId = lastEventId };
        try
        {
            await foreach (var e in reader.ReadAsync(stream.Body, ct).ConfigureAwait(false))
            {
                lock (_gate)
                {
                    _lastEventId = reader.LastEventId;
                }

                List<KeyValueEntry> details = [];
                if (e.LastEventId.Length > 0)
                {
                    details.Add(new("id", e.LastEventId));
                }

                if (e.Retry is { } retry)
                {
                    details.Add(new("retry", retry.ToString(CultureInfo.InvariantCulture)));
                }

                log.AddText(MessageDirection.Received, e.Type, e.Data, details);
            }

            await EndAsync(Strings.RealtimeStreamEnded).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Ended by DisconnectAsync or DisposeAsync.
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or HttpRequestException)
        {
            await EndAsync(Strings.RealtimeConnectionLost(e.Message)).ConfigureAwait(false);
        }
    }

    // The loop ended on its own: the first of the loop and DisconnectAsync to get here owns the teardown.
    private async Task EndAsync(string line)
    {
        ISseStream? owned;
        lock (_gate)
        {
            if (_ending)
            {
                return;
            }

            _ending = true;
            owned = _stream;
            _stream = null;
        }

        log.AddSystem(line);
        if (owned is not null)
        {
            await owned.DisposeAsync().ConfigureAwait(false);
        }

        SetState(SessionState.Disconnected);
    }

    private async Task TearDownAsync()
    {
        CancellationTokenSource? cts;
        ISseStream? stream;
        lock (_gate)
        {
            cts = _loopCts;
            stream = _stream;
            _loopCts = null;
            _stream = null;
        }

        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        if (stream is not null)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
        }

        await _loop.ConfigureAwait(false);
        cts?.Dispose();
    }

    private void SetState(SessionState state)
    {
        lock (_gate)
        {
            _state = state;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
