using Yaapic.Domain.Http;

namespace Yaapic.Core.Realtime.Mqtt;

/// <summary>What a connector needs to open an MQTT connection.</summary>
/// <param name="Host">The broker host.</param>
/// <param name="Port">The broker port.</param>
/// <param name="UseTls">Whether the connection uses TLS.</param>
/// <param name="ClientId">The client identifier.</param>
/// <param name="Username">The user name, or null.</param>
/// <param name="Password">The password, or null.</param>
/// <param name="Version">The protocol version.</param>
/// <param name="KeepAliveSeconds">The keep-alive period in seconds.</param>
/// <param name="CleanSession">Whether to start a clean session.</param>
/// <param name="ConnectTimeout">The connection timeout.</param>
/// <param name="DisplayUrl">The URL shown in the message log.</param>
public sealed record MqttConnectRequest(
    string Host,
    int Port,
    bool UseTls,
    string ClientId,
    string? Username,
    string? Password,
    MqttVersion Version,
    int KeepAliveSeconds,
    bool CleanSession,
    TimeSpan ConnectTimeout,
    Uri DisplayUrl);

/// <summary>A message published by the broker.</summary>
/// <param name="Topic">The topic.</param>
/// <param name="Payload">The payload.</param>
/// <param name="Qos">The quality of service.</param>
/// <param name="Retain">Whether the message was retained.</param>
public sealed record MqttIncoming(string Topic, byte[] Payload, int Qos, bool Retain);

/// <summary>Opens MQTT connections.</summary>
public interface IMqttConnector
{
    /// <summary>Opens a connection.</summary>
    /// <param name="request">What to connect to.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The open connection.</returns>
    /// <exception cref="RealtimeConnectException">The connection failed or the broker refused it; the message includes the reason.</exception>
    Task<IMqttConnection> ConnectAsync(MqttConnectRequest request, CancellationToken ct);
}

/// <summary>An open MQTT connection.</summary>
public interface IMqttConnection : IAsyncDisposable
{
    /// <summary>Raised when a message arrives.</summary>
    event EventHandler<MqttIncoming>? MessageReceived;

    /// <summary>Raised with the reason when the connection ends without a local request.</summary>
    event EventHandler<string>? Disconnected;

    /// <summary>Subscribes to a topic filter.</summary>
    /// <param name="topic">The topic filter.</param>
    /// <param name="qos">The requested quality of service.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The granted quality of service, or -1 when the broker refused.</returns>
    Task<int> SubscribeAsync(string topic, int qos, CancellationToken ct);

    /// <summary>Unsubscribes from a topic filter.</summary>
    /// <param name="topic">The topic filter.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the broker acknowledged.</returns>
    Task UnsubscribeAsync(string topic, CancellationToken ct);

    /// <summary>Publishes a message.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="qos">The quality of service.</param>
    /// <param name="retain">Whether the broker retains the message.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the publish was acknowledged as the quality of service requires.</returns>
    Task PublishAsync(string topic, byte[] payload, int qos, bool retain, CancellationToken ct);

    /// <summary>Sends DISCONNECT.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the connection is closed.</returns>
    Task DisconnectAsync(CancellationToken ct);
}
