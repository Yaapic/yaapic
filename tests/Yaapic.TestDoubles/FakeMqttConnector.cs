using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Mqtt;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IMqttConnector"/> that hands out one scripted <see cref="FakeMqttConnection"/>.</summary>
public sealed class FakeMqttConnector : IMqttConnector
{
    /// <summary>Gets the connection every successful connect returns; the test scripts it.</summary>
    public FakeMqttConnection Connection { get; } = new();

    /// <summary>Gets or sets the error the next connect throws.</summary>
    public RealtimeConnectException? ConnectError { get; set; }

    /// <summary>Gets the requests received, in order.</summary>
    public List<MqttConnectRequest> Requests { get; } = [];

    /// <inheritdoc />
    public Task<IMqttConnection> ConnectAsync(MqttConnectRequest request, CancellationToken ct)
    {
        Requests.Add(request);
        return ConnectError is { } error ? Task.FromException<IMqttConnection>(error) : Task.FromResult<IMqttConnection>(Connection);
    }
}

/// <summary>A scripted <see cref="IMqttConnection"/>: the test raises broker events and reads what the client did.</summary>
public sealed class FakeMqttConnection : IMqttConnection
{
    /// <inheritdoc />
    public event EventHandler<MqttIncoming>? MessageReceived;

    /// <inheritdoc />
    public event EventHandler<string>? Disconnected;

    /// <summary>Gets the topic filters the broker refuses.</summary>
    public HashSet<string> RefusedTopics { get; } = [];

    /// <summary>Gets the subscribe calls, in order.</summary>
    public List<(string Topic, int Qos)> Subscribed { get; } = [];

    /// <summary>Gets the unsubscribed topic filters.</summary>
    public List<string> Unsubscribed { get; } = [];

    /// <summary>Gets the publish calls, in order.</summary>
    public List<(string Topic, byte[] Payload, int Qos, bool Retain)> Published { get; } = [];

    /// <summary>Gets the number of DISCONNECT calls.</summary>
    public int Disconnects { get; private set; }

    /// <summary>Gets the number of disposals.</summary>
    public int Disposals { get; private set; }

    /// <summary>Raises a message from the broker.</summary>
    /// <param name="message">The message.</param>
    public void Push(MqttIncoming message) => MessageReceived?.Invoke(this, message);

    /// <summary>Raises a connection loss.</summary>
    /// <param name="reason">The reason.</param>
    public void Drop(string reason) => Disconnected?.Invoke(this, reason);

    /// <inheritdoc />
    public Task<int> SubscribeAsync(string topic, int qos, CancellationToken ct)
    {
        Subscribed.Add((topic, qos));
        return Task.FromResult(RefusedTopics.Contains(topic) ? -1 : qos);
    }

    /// <inheritdoc />
    public Task UnsubscribeAsync(string topic, CancellationToken ct)
    {
        Unsubscribed.Add(topic);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task PublishAsync(string topic, byte[] payload, int qos, bool retain, CancellationToken ct)
    {
        Published.Add((topic, payload, qos, retain));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DisconnectAsync(CancellationToken ct)
    {
        Disconnects++;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}
