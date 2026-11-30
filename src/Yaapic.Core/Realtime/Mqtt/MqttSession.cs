using System.Globalization;
using System.Text;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime.Mqtt;

/// <summary>An MQTT session: connects, keeps the subscriptions, publishes and logs incoming messages (ADR 0026).</summary>
/// <param name="connector">The connector.</param>
/// <param name="log">The message log.</param>
/// <param name="time">The clock.</param>
public sealed class MqttSession(IMqttConnector connector, MessageLog log, TimeProvider time) : IAsyncDisposable
{
    private static readonly TimeSpan CloseCap = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private IMqttConnection? _connection;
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

    /// <summary>Connects and subscribes; ignored unless the session is disconnected.</summary>
    /// <param name="request">The resolved connect request.</param>
    /// <param name="subscriptions">The subscriptions; only the enabled ones are subscribed.</param>
    /// <param name="unresolved">The unresolved variable names to report.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the connection attempt and the subscriptions ended.</returns>
    public async Task ConnectAsync(
        MqttConnectRequest request, IReadOnlyList<MqttSubscription> subscriptions, IReadOnlyList<string> unresolved, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(subscriptions);
        ArgumentNullException.ThrowIfNull(unresolved);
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
        if (unresolved.Count > 0)
        {
            log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", unresolved)));
        }

        var started = time.GetTimestamp();
        IMqttConnection connection;
        try
        {
            connection = await connector.ConnectAsync(request, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is RealtimeConnectException or OperationCanceledException)
        {
            log.AddSystem(Strings.RealtimeConnectFailed(e.Message));
            SetState(SessionState.Disconnected);
            return;
        }

        connection.MessageReceived += OnMessage;
        connection.Disconnected += OnDisconnected;
        log.AddSystem(Strings.MqttConnected(request.DisplayUrl, (long)time.GetElapsedTime(started).TotalMilliseconds, request.ClientId));
        lock (_gate)
        {
            _connection = connection;
            _state = SessionState.Connected;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        foreach (var subscription in subscriptions.Where(s => s.Enabled))
        {
            await SubscribeAsync(connection, subscription, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Subscribes when the subscription is enabled, else unsubscribes; ignored unless connected.</summary>
    /// <param name="subscription">The subscription.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the broker answered.</returns>
    public async Task SetSubscriptionAsync(MqttSubscription subscription, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        IMqttConnection? connection;
        lock (_gate)
        {
            connection = _state == SessionState.Connected ? _connection : null;
        }

        if (connection is null)
        {
            return;
        }

        if (subscription.Enabled)
        {
            await SubscribeAsync(connection, subscription, ct).ConfigureAwait(false);
            return;
        }

        try
        {
            await connection.UnsubscribeAsync(subscription.Topic, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            log.AddSystem(Strings.RealtimeConnectionLost(e.Message));
        }
    }

    /// <summary>Publishes a message.</summary>
    /// <param name="topic">The topic, without wildcards.</param>
    /// <param name="payload">The payload with its variables resolved.</param>
    /// <param name="format">The payload format.</param>
    /// <param name="qos">The quality of service.</param>
    /// <param name="retain">Whether the broker retains the message.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>An error message when nothing was sent, else null.</returns>
    public async Task<string?> PublishAsync(string topic, string payload, MessageFormat format, int qos, bool retain, CancellationToken ct)
    {
        IMqttConnection? connection;
        lock (_gate)
        {
            connection = _state == SessionState.Connected ? _connection : null;
        }

        if (connection is null)
        {
            return Strings.RealtimeNotConnected;
        }

        if (string.IsNullOrWhiteSpace(topic) || topic.AsSpan().IndexOfAny('+', '#') >= 0)
        {
            return Strings.MqttTopicInvalid;
        }

        var encoded = PayloadCodec.Encode(payload, format);
        if (encoded.Error is not null)
        {
            return encoded.Error;
        }

        var bytes = encoded.Binary ?? Encoding.UTF8.GetBytes(encoded.Text!);
        try
        {
            await connection.PublishAsync(topic, bytes, qos, retain, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            return Strings.RealtimeConnectionLost(e.Message);
        }

        var details = Details(qos, retain);
        if (encoded.Text is { } text)
        {
            log.AddText(MessageDirection.Sent, topic, text, details);
        }
        else
        {
            log.AddBinary(MessageDirection.Sent, topic, bytes, details);
        }

        return null;
    }

    /// <summary>Sends DISCONNECT, giving up after five seconds.</summary>
    /// <returns>A task that completes when the session is disconnected.</returns>
    public async Task DisconnectAsync()
    {
        IMqttConnection? connection;
        lock (_gate)
        {
            if (_state != SessionState.Connected || _ending)
            {
                return;
            }

            _ending = true;
            _state = SessionState.Disconnecting;
            connection = _connection;
            _connection = null;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        if (connection is not null)
        {
            try
            {
                using var cap = new CancellationTokenSource(CloseCap, time);
                await connection.DisconnectAsync(cap.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or InvalidOperationException)
            {
                // The disposal below drops the connection.
            }

            await ReleaseAsync(connection).ConfigureAwait(false);
        }

        log.AddSystem(Strings.RealtimeDisconnected);
        SetState(SessionState.Disconnected);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        IMqttConnection? connection;
        lock (_gate)
        {
            _ending = true;
            connection = _connection;
            _connection = null;
            _state = SessionState.Disconnected;
        }

        if (connection is not null)
        {
            await ReleaseAsync(connection).ConfigureAwait(false);
        }
    }

    private static List<KeyValueEntry> Details(int qos, bool retain) =>
    [
        new("qos", qos.ToString(CultureInfo.InvariantCulture)),
        new("retain", retain ? "true" : "false"),
    ];

    private async Task SubscribeAsync(IMqttConnection connection, MqttSubscription subscription, CancellationToken ct)
    {
        int granted;
        try
        {
            granted = await connection.SubscribeAsync(subscription.Topic, subscription.Qos, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            log.AddSystem(Strings.RealtimeConnectionLost(e.Message));
            return;
        }

        log.AddSystem(granted < 0
            ? Strings.MqttSubscriptionRefused(subscription.Topic)
            : Strings.MqttSubscribed(subscription.Topic, granted));
    }

    private void OnMessage(object? sender, MqttIncoming message)
    {
        var details = Details(message.Qos, message.Retain);
        if (PayloadCodec.TryDecodeUtf8(message.Payload, out var text))
        {
            log.AddText(MessageDirection.Received, message.Topic, text, details);
        }
        else
        {
            log.AddBinary(MessageDirection.Received, message.Topic, message.Payload, details);
        }
    }

    private void OnDisconnected(object? sender, string reason) => _ = EndAsync(reason);

    // The broker or the network ended the connection: the first of this and DisconnectAsync to get here owns the teardown.
    private async Task EndAsync(string reason)
    {
        IMqttConnection? connection;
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

        log.AddSystem(Strings.RealtimeConnectionLost(reason));
        if (connection is not null)
        {
            await ReleaseAsync(connection).ConfigureAwait(false);
        }

        SetState(SessionState.Disconnected);
    }

    private async Task ReleaseAsync(IMqttConnection connection)
    {
        connection.MessageReceived -= OnMessage;
        connection.Disconnected -= OnDisconnected;
        await connection.DisposeAsync().ConfigureAwait(false);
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
