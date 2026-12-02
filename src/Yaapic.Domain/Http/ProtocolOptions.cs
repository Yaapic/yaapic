namespace Yaapic.Domain.Http;

/// <summary>How a message payload is written.</summary>
public enum MessageFormat
{
    /// <summary>Plain text.</summary>
    Text,

    /// <summary>JSON text.</summary>
    Json,

    /// <summary>Base64-encoded bytes.</summary>
    Base64,
}

/// <summary>The options of a WebSocket request.</summary>
/// <param name="Subprotocols">The requested subprotocols, comma separated.</param>
/// <param name="Message">The message to send.</param>
/// <param name="MessageFormat">The format of <paramref name="Message"/>.</param>
public sealed record WebSocketOptions(string Subprotocols, string Message, MessageFormat MessageFormat)
{
    /// <summary>Gets the default options.</summary>
    public static WebSocketOptions Default { get; } = new("", "", MessageFormat.Text);
}

/// <summary>The options of a Socket.IO request.</summary>
/// <param name="Path">The Engine.IO path.</param>
/// <param name="Namespace">The namespace.</param>
/// <param name="Auth">The auth payload.</param>
/// <param name="Event">The event name to emit.</param>
/// <param name="Args">The event arguments.</param>
/// <param name="Ack">Whether an acknowledgement is requested.</param>
public sealed record SocketIoOptions(string Path, string Namespace, string Auth, string Event, string Args, bool Ack)
{
    /// <summary>Gets the default options.</summary>
    public static SocketIoOptions Default { get; } = new("/socket.io/", "/", "", "", "", false);
}

/// <summary>The MQTT protocol version.</summary>
public enum MqttVersion
{
    /// <summary>MQTT 3.1.1.</summary>
    V311,

    /// <summary>MQTT 5.0.</summary>
    V500,
}

/// <summary>An MQTT topic subscription.</summary>
public sealed record MqttSubscription
{
    /// <summary>Initializes a subscription.</summary>
    /// <param name="topic">The topic filter.</param>
    /// <param name="qos">The quality of service, 0 to 2.</param>
    /// <param name="enabled">Whether the subscription is active.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="qos"/> is not between 0 and 2.</exception>
    public MqttSubscription(string topic, int qos, bool enabled)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(qos, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(qos, 2);
        Topic = topic;
        Qos = qos;
        Enabled = enabled;
    }

    /// <summary>Gets the topic filter.</summary>
    public string Topic { get; init; }

    /// <summary>Gets the quality of service, 0 to 2.</summary>
    public int Qos { get; init; }

    /// <summary>Gets a value indicating whether the subscription is active.</summary>
    public bool Enabled { get; init; }
}

/// <summary>The options of an MQTT request.</summary>
public sealed record MqttOptions
{
    /// <summary>Initializes MQTT options.</summary>
    /// <param name="clientId">The client identifier.</param>
    /// <param name="username">The user name.</param>
    /// <param name="password">The password.</param>
    /// <param name="version">The protocol version.</param>
    /// <param name="keepAliveSeconds">The keep-alive period, 0 to 65 535.</param>
    /// <param name="cleanSession">Whether to start a clean session.</param>
    /// <param name="subscriptions">The subscriptions.</param>
    /// <param name="topic">The topic to publish to.</param>
    /// <param name="payload">The payload to publish.</param>
    /// <param name="payloadFormat">The format of <paramref name="payload"/>.</param>
    /// <param name="qos">The publish quality of service, 0 to 2.</param>
    /// <param name="retain">Whether the message is retained.</param>
    /// <exception cref="ArgumentOutOfRangeException">A range is violated.</exception>
    public MqttOptions(
        string clientId,
        string username,
        string password,
        MqttVersion version,
        int keepAliveSeconds,
        bool cleanSession,
        IReadOnlyList<MqttSubscription> subscriptions,
        string topic,
        string payload,
        MessageFormat payloadFormat,
        int qos,
        bool retain)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(keepAliveSeconds, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(keepAliveSeconds, 65535);
        ArgumentOutOfRangeException.ThrowIfLessThan(qos, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(qos, 2);
        ClientId = clientId;
        Username = username;
        Password = password;
        Version = version;
        KeepAliveSeconds = keepAliveSeconds;
        CleanSession = cleanSession;
        Subscriptions = subscriptions;
        Topic = topic;
        Payload = payload;
        PayloadFormat = payloadFormat;
        Qos = qos;
        Retain = retain;
    }

    /// <summary>Gets the default options.</summary>
    public static MqttOptions Default { get; } = new("", "", "", MqttVersion.V311, 60, true, [], "", "", MessageFormat.Text, 0, false);

    /// <summary>Gets the client identifier.</summary>
    public string ClientId { get; init; }

    /// <summary>Gets the user name.</summary>
    public string Username { get; init; }

    /// <summary>Gets the password.</summary>
    public string Password { get; init; }

    /// <summary>Gets the protocol version.</summary>
    public MqttVersion Version { get; init; }

    /// <summary>Gets the keep-alive period in seconds.</summary>
    public int KeepAliveSeconds { get; init; }

    /// <summary>Gets a value indicating whether to start a clean session.</summary>
    public bool CleanSession { get; init; }

    /// <summary>Gets the subscriptions.</summary>
    public IReadOnlyList<MqttSubscription> Subscriptions { get; init; }

    /// <summary>Gets the topic to publish to.</summary>
    public string Topic { get; init; }

    /// <summary>Gets the payload to publish.</summary>
    public string Payload { get; init; }

    /// <summary>Gets the format of <see cref="Payload"/>.</summary>
    public MessageFormat PayloadFormat { get; init; }

    /// <summary>Gets the publish quality of service.</summary>
    public int Qos { get; init; }

    /// <summary>Gets a value indicating whether the message is retained.</summary>
    public bool Retain { get; init; }

    /// <summary>Compares two option sets by value, comparing <see cref="Subscriptions"/> by sequence.</summary>
    /// <param name="other">The options to compare with.</param>
    /// <returns><see langword="true"/> when every member is equal.</returns>
    public bool Equals(MqttOptions? other) =>
        other is not null
        && ClientId == other.ClientId
        && Username == other.Username
        && Password == other.Password
        && Version == other.Version
        && KeepAliveSeconds == other.KeepAliveSeconds
        && CleanSession == other.CleanSession
        && Topic == other.Topic
        && Payload == other.Payload
        && PayloadFormat == other.PayloadFormat
        && Qos == other.Qos
        && Retain == other.Retain
        && Subscriptions.SequenceEqual(other.Subscriptions);

    /// <summary>Gets a hash code consistent with <see cref="Equals(MqttOptions?)"/>.</summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(ClientId);
        hash.Add(Username);
        hash.Add(Password);
        hash.Add(Version);
        hash.Add(KeepAliveSeconds);
        hash.Add(CleanSession);
        hash.Add(Topic);
        hash.Add(Payload);
        hash.Add(PayloadFormat);
        hash.Add(Qos);
        hash.Add(Retain);
        foreach (var s in Subscriptions)
        {
            hash.Add(s);
        }

        return hash.ToHashCode();
    }
}

/// <summary>Where a gRPC schema comes from.</summary>
public enum GrpcSchemaSource
{
    /// <summary>Server reflection.</summary>
    Reflection,

    /// <summary>Local .proto files.</summary>
    Files,
}

/// <summary>The options of a gRPC request.</summary>
/// <param name="Source">The schema source.</param>
/// <param name="ProtoFiles">The .proto files used when <paramref name="Source"/> is <see cref="GrpcSchemaSource.Files"/>.</param>
/// <param name="ImportPaths">The import search paths.</param>
/// <param name="Method">The full method name.</param>
/// <param name="Message">The request message as JSON.</param>
public sealed record GrpcOptions(
    GrpcSchemaSource Source,
    IReadOnlyList<string> ProtoFiles,
    IReadOnlyList<string> ImportPaths,
    string Method,
    string Message)
{
    /// <summary>Gets the default options.</summary>
    public static GrpcOptions Default { get; } = new(GrpcSchemaSource.Reflection, [], [], "", "");

    /// <summary>Compares two option sets by value, comparing the lists by sequence.</summary>
    /// <param name="other">The options to compare with.</param>
    /// <returns><see langword="true"/> when every member is equal.</returns>
    public bool Equals(GrpcOptions? other) =>
        other is not null
        && Source == other.Source
        && Method == other.Method
        && Message == other.Message
        && ProtoFiles.SequenceEqual(other.ProtoFiles)
        && ImportPaths.SequenceEqual(other.ImportPaths);

    /// <summary>Gets a hash code consistent with <see cref="Equals(GrpcOptions?)"/>.</summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Source);
        hash.Add(Method);
        hash.Add(Message);
        foreach (var p in ProtoFiles)
        {
            hash.Add(p);
        }

        foreach (var p in ImportPaths)
        {
            hash.Add(p);
        }

        return hash.ToHashCode();
    }
}
