using System.Text;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime.WebSockets;

/// <summary>A WebSocket session: connects, sends composer messages, logs what arrives and closes (ADR 0026).</summary>
/// <param name="connector">The connector.</param>
/// <param name="log">The message log.</param>
/// <param name="time">The clock.</param>
public sealed class WebSocketSession(IWebSocketConnector connector, MessageLog log, TimeProvider time) : IAsyncDisposable
{
    private static readonly TimeSpan CloseCap = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private IWebSocketConnection? _connection;
    private CancellationTokenSource? _loopCts;
    private Task _loop = Task.CompletedTask;
    private SessionState _state;
    private bool _ending;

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

    /// <summary>Connects; ignored unless the session is disconnected.</summary>
    /// <param name="target">The resolved target.</param>
    /// <param name="subprotocols">The comma-separated subprotocols to offer.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the connection attempt ended.</returns>
    public async Task ConnectAsync(ProtocolTarget target, string subprotocols, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        lock (_gate)
        {
            if (_state != SessionState.Disconnected)
            {
                return;
            }

            _state = SessionState.Connecting;
            _ending = false;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        if (target.Unresolved.Count > 0)
        {
            log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", target.Unresolved)));
        }

        var offered = (subprotocols ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var started = time.GetTimestamp();
        IWebSocketConnection connection;
        try
        {
            connection = await connector.ConnectAsync(new(target.Url, target.Headers, offered, target.ConnectTimeout), ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is RealtimeConnectException or OperationCanceledException)
        {
            log.AddSystem(e is RealtimeConnectException { HttpStatus: { } status }
                ? Strings.RealtimeConnectFailedHttp(e.Message, status)
                : Strings.RealtimeConnectFailed(e.Message));
            SetState(SessionState.Disconnected);
            return;
        }

        foreach (var header in connection.SkippedHeaders)
        {
            log.AddSystem(Strings.WebsocketHeaderSkipped(header));
        }

        var ms = (long)time.GetElapsedTime(started).TotalMilliseconds;
        log.AddSystem(connection.Subprotocol is { Length: > 0 } sub
            ? Strings.RealtimeConnectedSubprotocol(target.Url, ms, sub)
            : Strings.RealtimeConnected(target.Url, ms));
        var cts = new CancellationTokenSource();
        lock (_gate)
        {
            _connection = connection;
            _loopCts = cts;
            _state = SessionState.Connected;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        _loop = Task.Run(() => ReceiveLoopAsync(connection, cts.Token), CancellationToken.None);
    }

    /// <summary>Sends a composer message.</summary>
    /// <param name="resolvedText">The text with its variables resolved.</param>
    /// <param name="format">The composer format.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>An error message when nothing was sent, else null.</returns>
    public async Task<string?> SendAsync(string resolvedText, MessageFormat format, CancellationToken ct)
    {
        IWebSocketConnection? connection;
        lock (_gate)
        {
            connection = _state == SessionState.Connected ? _connection : null;
        }

        if (connection is null)
        {
            return Strings.RealtimeNotConnected;
        }

        var encoded = PayloadCodec.Encode(resolvedText, format);
        if (encoded.Error is not null)
        {
            return encoded.Error;
        }

        var frame = encoded.Text is { } text ? new RealtimeFrame(false, Encoding.UTF8.GetBytes(text)) : new RealtimeFrame(true, encoded.Binary!);
        try
        {
            await connection.SendAsync(frame, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.Net.WebSockets.WebSocketException)
        {
            return Strings.RealtimeConnectionLost(e.Message);
        }

        if (encoded.Text is { } sent)
        {
            log.AddText(MessageDirection.Sent, string.Empty, sent);
        }
        else
        {
            log.AddBinary(MessageDirection.Sent, string.Empty, frame.Data);
        }

        return null;
    }

    /// <summary>Closes the connection with code 1000, aborting after five seconds.</summary>
    /// <returns>A task that completes when the session is disconnected.</returns>
    public async Task DisconnectAsync()
    {
        IWebSocketConnection? connection;
        lock (_gate)
        {
            if (_state != SessionState.Connected || _ending)
            {
                return;
            }

            _ending = true;
            _state = SessionState.Disconnecting;
            connection = _connection;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        if (connection is not null)
        {
            using var cap = new CancellationTokenSource(CloseCap, time);
            try
            {
                await connection.CloseAsync(1000, "Normal closure", cap.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or InvalidOperationException
                or System.Net.WebSockets.WebSocketException)
            {
                // The abort below drops the connection.
            }
        }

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

    private async Task ReceiveLoopAsync(IWebSocketConnection connection, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                var received = await connection.ReceiveAsync(ct).ConfigureAwait(false);
                if (received.Frame is { } frame)
                {
                    LogReceived(frame);
                    continue;
                }

                if (received.TooBig)
                {
                    await EndAsync(Strings.RealtimeMessageTooBig, close: true).ConfigureAwait(false);
                }
                else
                {
                    await EndAsync(Strings.RealtimeClosedByServer(received.CloseCode, received.CloseReason), close: false).ConfigureAwait(false);
                }

                return;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Ended by DisconnectAsync or DisposeAsync.
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.Net.WebSockets.WebSocketException)
        {
            await EndAsync(Strings.RealtimeConnectionLost(e.Message), close: false).ConfigureAwait(false);
        }
    }

    private void LogReceived(RealtimeFrame frame)
    {
        if (!frame.IsBinary && PayloadCodec.TryDecodeUtf8(frame.Data, out var text))
        {
            log.AddText(MessageDirection.Received, string.Empty, text);
        }
        else
        {
            log.AddBinary(MessageDirection.Received, string.Empty, frame.Data);
        }
    }

    // The loop ended on its own: the first of the loop and DisconnectAsync to get here owns the teardown.
    private async Task EndAsync(string line, bool close)
    {
        IWebSocketConnection? connection;
        lock (_gate)
        {
            if (_ending)
            {
                return;
            }

            _ending = true;
            connection = _connection;
        }

        log.AddSystem(line);
        if (close && connection is not null)
        {
            try
            {
                using var cap = new CancellationTokenSource(CloseCap, time);
                await connection.CloseAsync(1009, "Message too big", cap.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or InvalidOperationException
                or System.Net.WebSockets.WebSocketException)
            {
                // The connection is dropped below anyway.
            }
        }

        IWebSocketConnection? owned;
        lock (_gate)
        {
            owned = _connection;
            _connection = null;
        }

        if (owned is not null)
        {
            await owned.DisposeAsync().ConfigureAwait(false);
        }

        SetState(SessionState.Disconnected);
    }

    private async Task TearDownAsync()
    {
        CancellationTokenSource? cts;
        IWebSocketConnection? connection;
        lock (_gate)
        {
            cts = _loopCts;
            connection = _connection;
            _loopCts = null;
            _connection = null;
        }

        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        if (connection is not null)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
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
