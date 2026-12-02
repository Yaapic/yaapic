using System.Text;
using System.Text.Json;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime.SocketIo;

/// <summary>A Socket.IO v5 client session over a WebSocket: handshake, namespace connect, heartbeat, events and acknowledgements (ADR 0026).</summary>
/// <param name="connector">The WebSocket connector.</param>
/// <param name="log">The message log.</param>
/// <param name="time">The clock.</param>
public sealed class SocketIoSession(IWebSocketConnector connector, MessageLog log, TimeProvider time) : IAsyncDisposable
{
    private static readonly TimeSpan CloseCap = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private IWebSocketConnection? _connection;
    private CancellationTokenSource? _loopCts;
    private Task _loop = Task.CompletedTask;
    private SessionState _state;
    private bool _ending;
    private string _namespace = "/";
    private int _nextAckId;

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

    /// <summary>Connects and joins the namespace; ignored unless the session is disconnected.</summary>
    /// <param name="target">The resolved target.</param>
    /// <param name="options">The Socket.IO options, with their variables resolved.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the connection attempt ended.</returns>
    public async Task ConnectAsync(ProtocolTarget target, SocketIoOptions options, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(options);
        lock (_gate)
        {
            if (_state != SessionState.Disconnected)
            {
                return;
            }

            _state = SessionState.Connecting;
            _ending = false;
            _nextAckId = 0;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        if (target.Unresolved.Count > 0)
        {
            log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", target.Unresolved)));
        }

        if (!AuthIsValid(options.Auth))
        {
            log.AddSystem(Strings.SocketioAuthNotObject);
            SetState(SessionState.Disconnected);
            return;
        }

        var ns = options.Namespace.StartsWith('/') ? options.Namespace : "/" + options.Namespace;
        var started = time.GetTimestamp();
        IWebSocketConnection connection;
        try
        {
            var url = SocketIoUrl.Build(target.Url, options.Path, []);
            connection = await connector.ConnectAsync(new(url, target.Headers, [], target.ConnectTimeout), ct).ConfigureAwait(false);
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

        var (open, sid, error) = await HandshakeAsync(connection, ns, options.Auth, target.ConnectTimeout, ct).ConfigureAwait(false);
        if (open is null)
        {
            log.AddSystem(Strings.RealtimeConnectFailed(error));
            await CloseQuietlyAsync(connection, 1000).ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
            SetState(SessionState.Disconnected);
            return;
        }

        log.AddSystem(Strings.SocketioConnected(target.Url, (long)time.GetElapsedTime(started).TotalMilliseconds, sid));
        var cts = new CancellationTokenSource();
        lock (_gate)
        {
            _connection = connection;
            _loopCts = cts;
            _namespace = ns;
            _state = SessionState.Connected;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        var idle = TimeSpan.FromMilliseconds((long)open.PingIntervalMs + open.PingTimeoutMs);
        _loop = Task.Run(() => ReceiveLoopAsync(connection, ns, idle, cts.Token), CancellationToken.None);
    }

    /// <summary>Emits an event.</summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="argsText">The arguments as typed by the user (empty, a JSON array or any JSON value).</param>
    /// <param name="ack">Whether to ask the server for an acknowledgement.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>An error message when nothing was sent, else null.</returns>
    public async Task<string?> EmitAsync(string eventName, string argsText, bool ack, CancellationToken ct)
    {
        IWebSocketConnection? connection;
        string ns;
        lock (_gate)
        {
            connection = _state == SessionState.Connected ? _connection : null;
            ns = _namespace;
        }

        if (connection is null)
        {
            return Strings.RealtimeNotConnected;
        }

        if (string.IsNullOrWhiteSpace(eventName))
        {
            return Strings.SocketioEventNameRequired;
        }

        if (!SocketIoCodec.TryBuildEventData(eventName, argsText ?? string.Empty, out var json, out var error))
        {
            return error;
        }

        int? id = ack ? Interlocked.Increment(ref _nextAckId) : null;
        try
        {
            await SendSocketAsync(connection, new(SocketIoPacketType.Event, ns, id, json, 0), ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.Net.WebSockets.WebSocketException)
        {
            return Strings.RealtimeConnectionLost(e.Message);
        }

        log.AddText(MessageDirection.Sent, id is null ? eventName : $"{eventName} #{id}", SocketIoCodec.EventArgs(json) ?? "[]");
        return null;
    }

    /// <summary>Leaves the namespace and closes the connection with code 1000.</summary>
    /// <returns>A task that completes when the session is disconnected.</returns>
    public async Task DisconnectAsync()
    {
        IWebSocketConnection? connection;
        string ns;
        lock (_gate)
        {
            if (_state != SessionState.Connected || _ending)
            {
                return;
            }

            _ending = true;
            _state = SessionState.Disconnecting;
            connection = _connection;
            ns = _namespace;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        if (connection is not null)
        {
            using var cap = new CancellationTokenSource(CloseCap, time);
            try
            {
                await SendSocketAsync(connection, new(SocketIoPacketType.Disconnect, ns, null, null, 0), cap.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (IsConnectionError(e))
            {
                // The close below drops the connection anyway.
            }

            await CloseQuietlyAsync(connection, 1000).ConfigureAwait(false);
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

        _sendGate.Dispose();
    }

    private static bool IsConnectionError(Exception e) =>
        e is IOException or OperationCanceledException or InvalidOperationException or System.Net.WebSockets.WebSocketException;

    private static bool AuthIsValid(string auth)
    {
        if (string.IsNullOrWhiteSpace(auth))
        {
            return true;
        }

        try
        {
            using var doc = JsonDocument.Parse(auth);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string StringMember(string? json, string name)
    {
        try
        {
            using var doc = JsonDocument.Parse(json ?? "{}");
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
                    ? v.GetString()!
                    : json ?? string.Empty;
        }
        catch (JsonException)
        {
            return json ?? string.Empty;
        }
    }

    private static bool TryReadPacket(RealtimeFrame frame, out EngineIoPacket packet)
    {
        packet = new EngineIoPacket(EngineIoPacketType.Noop, string.Empty);
        return !frame.IsBinary && PayloadCodec.TryDecodeUtf8(frame.Data, out var text) && EngineIoPacket.TryParse(text, out packet);
    }

    // Reads the Engine.IO open packet, sends the namespace connect and waits for its answer.
    private async Task<(EngineIoOpen? Open, string Sid, string Error)> HandshakeAsync(
        IWebSocketConnection connection, string ns, string auth, TimeSpan timeout, CancellationToken ct)
    {
        using var timer = new CancellationTokenSource(timeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timer.Token);
        var token = linked.Token;
        EngineIoOpen? open = null;
        try
        {
            while (true)
            {
                var received = await connection.ReceiveAsync(token).ConfigureAwait(false);
                if (received.Frame is not { } frame)
                {
                    return (null, string.Empty, received.TooBig
                        ? Strings.RealtimeMessageTooBig
                        : Strings.RealtimeClosedByServer(received.CloseCode, received.CloseReason));
                }

                if (!TryReadPacket(frame, out var packet))
                {
                    return (null, string.Empty, Strings.SocketioInvalidPacket);
                }

                switch (packet.Type)
                {
                    case EngineIoPacketType.Open when open is null:
                        if (!EngineIoOpen.TryParse(packet.Data, out var parsed))
                        {
                            return (null, string.Empty, Strings.SocketioInvalidPacket);
                        }

                        open = parsed;
                        var data = string.IsNullOrWhiteSpace(auth) ? null : auth.Trim();
                        await SendSocketAsync(connection, new(SocketIoPacketType.Connect, ns, null, data, 0), token).ConfigureAwait(false);
                        break;
                    case EngineIoPacketType.Ping:
                        await SendEngineAsync(connection, EngineIoPacketType.Pong, string.Empty, token).ConfigureAwait(false);
                        break;
                    case EngineIoPacketType.Close:
                        return (null, string.Empty, Strings.SocketioDisconnectedByServer);
                    case EngineIoPacketType.Message when open is not null:
                        if (!SocketIoCodec.TryDecode(packet.Data, out var s, out var decodeError))
                        {
                            return (null, string.Empty, decodeError ?? Strings.SocketioInvalidPacket);
                        }

                        if (s.Namespace != ns)
                        {
                            break;
                        }

                        if (s.Type == SocketIoPacketType.Connect)
                        {
                            return (open, StringMember(s.DataJson, "sid"), string.Empty);
                        }

                        if (s.Type == SocketIoPacketType.ConnectError)
                        {
                            return (null, string.Empty, StringMember(s.DataJson, "message"));
                        }

                        break;
                    default:
                        return (null, string.Empty, Strings.SocketioInvalidPacket);
                }
            }
        }
        catch (OperationCanceledException e)
        {
            return (null, string.Empty, timer.IsCancellationRequested
                ? Strings.RealtimeTimedOut((long)timeout.TotalSeconds)
                : e.Message);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.Net.WebSockets.WebSocketException)
        {
            return (null, string.Empty, e.Message);
        }
    }

    private async Task ReceiveLoopAsync(IWebSocketConnection connection, string ns, TimeSpan idle, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                // The heartbeat: any packet re-arms the timer, silence for pingInterval + pingTimeout ends the session.
                using var timer = new CancellationTokenSource(idle, time);
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timer.Token);
                WebSocketReceive received;
                try
                {
                    received = await connection.ReceiveAsync(linked.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    await EndAsync(Strings.SocketioPingTimeout, 1000).ConfigureAwait(false);
                    return;
                }

                if (received.Frame is not { } frame)
                {
                    await EndAsync(
                        received.TooBig ? Strings.RealtimeMessageTooBig : Strings.RealtimeClosedByServer(received.CloseCode, received.CloseReason),
                        received.TooBig ? 1009 : null).ConfigureAwait(false);
                    return;
                }

                if (await HandleAsync(connection, ns, frame, ct).ConfigureAwait(false))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Ended by DisconnectAsync or DisposeAsync.
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.Net.WebSockets.WebSocketException)
        {
            await EndAsync(Strings.RealtimeConnectionLost(e.Message), null).ConfigureAwait(false);
        }
    }

    // Returns true when the session ended.
    private async Task<bool> HandleAsync(IWebSocketConnection connection, string ns, RealtimeFrame frame, CancellationToken ct)
    {
        if (!TryReadPacket(frame, out var packet))
        {
            return false;
        }

        switch (packet.Type)
        {
            case EngineIoPacketType.Ping:
                await SendEngineAsync(connection, EngineIoPacketType.Pong, string.Empty, ct).ConfigureAwait(false);
                return false;
            case EngineIoPacketType.Close:
                await EndAsync(Strings.SocketioDisconnectedByServer, 1000).ConfigureAwait(false);
                return true;
            case EngineIoPacketType.Message when SocketIoCodec.TryDecode(packet.Data, out var s, out _) && s.Namespace == ns:
                return await HandleSocketPacketAsync(connection, ns, s, ct).ConfigureAwait(false);
            default:
                return false;
        }
    }

    private async Task<bool> HandleSocketPacketAsync(IWebSocketConnection connection, string ns, SocketIoPacket s, CancellationToken ct)
    {
        var json = s.DataJson ?? "[]";
        switch (s.Type)
        {
            case SocketIoPacketType.Event:
                var name = SocketIoCodec.EventName(json) ?? string.Empty;
                log.AddText(MessageDirection.Received, name, SocketIoCodec.EventArgs(json) ?? json);
                if (s.Id is { } id)
                {
                    await SendSocketAsync(connection, new(SocketIoPacketType.Ack, ns, id, "[]", 0), ct).ConfigureAwait(false);
                    log.AddSystem(Strings.SocketioAcknowledged(name, id));
                }

                return false;
            case SocketIoPacketType.Ack:
                log.AddText(MessageDirection.Received, $"ack {s.Id}", json);
                return false;
            case SocketIoPacketType.Disconnect:
                await EndAsync(Strings.SocketioDisconnectedByServer, 1000).ConfigureAwait(false);
                return true;
            case SocketIoPacketType.BinaryEvent or SocketIoPacketType.BinaryAck:
                log.AddSystem(Strings.SocketioBinaryUnsupported);
                return false;
            default:
                return false;
        }
    }

    private Task SendSocketAsync(IWebSocketConnection connection, SocketIoPacket packet, CancellationToken ct) =>
        SendEngineAsync(connection, EngineIoPacketType.Message, SocketIoCodec.Encode(packet), ct);

    // A WebSocket allows one send at a time; pongs, acknowledgements and emits share this gate.
    private async Task SendEngineAsync(IWebSocketConnection connection, EngineIoPacketType type, string data, CancellationToken ct)
    {
        var frame = new RealtimeFrame(false, Encoding.UTF8.GetBytes(new EngineIoPacket(type, data).Format()));
        await _sendGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await connection.SendAsync(frame, ct).ConfigureAwait(false);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private async Task CloseQuietlyAsync(IWebSocketConnection connection, int code)
    {
        using var cap = new CancellationTokenSource(CloseCap, time);
        try
        {
            await connection.CloseAsync(code, "Normal closure", cap.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (IsConnectionError(e))
        {
            // The connection is disposed right after.
        }
    }

    // The loop ended on its own: the first of the loop and DisconnectAsync to get here owns the teardown.
    private async Task EndAsync(string line, int? closeCode)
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
            _connection = null;
        }

        log.AddSystem(line);
        if (connection is not null)
        {
            if (closeCode is { } code)
            {
                await CloseQuietlyAsync(connection, code).ConfigureAwait(false);
            }

            await connection.DisposeAsync().ConfigureAwait(false);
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
