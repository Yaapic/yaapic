using Yaapic.Domain.Http;

namespace Yaapic.Infrastructure.Storage;

/// <summary>Maps the protocol and its options to and from the request file sections; default values are omitted.</summary>
internal static class ProtocolMapper
{
    /// <summary>Gets the file text of a protocol; <see langword="null"/> for HTTP.</summary>
    /// <param name="protocol">The protocol.</param>
    /// <returns>The text, or <see langword="null"/>.</returns>
    public static string? ProtocolText(RequestProtocol protocol) => protocol switch
    {
        RequestProtocol.WebSocket => "websocket",
        RequestProtocol.Sse => "sse",
        RequestProtocol.SocketIo => "socketio",
        RequestProtocol.Mqtt => "mqtt",
        RequestProtocol.Grpc => "grpc",
        _ => null,
    };

    /// <summary>Reads a protocol text; a missing or unknown value is HTTP.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The protocol.</returns>
    public static RequestProtocol ReadProtocol(string? text) => text switch
    {
        "websocket" => RequestProtocol.WebSocket,
        "sse" => RequestProtocol.Sse,
        "socketio" => RequestProtocol.SocketIo,
        "mqtt" => RequestProtocol.Mqtt,
        "grpc" => RequestProtocol.Grpc,
        _ => RequestProtocol.Http,
    };

    /// <summary>Maps WebSocket options; <see langword="null"/> when all are defaults.</summary>
    /// <param name="o">The options.</param>
    /// <returns>The DTO, or <see langword="null"/>.</returns>
    public static WebSocketDto? ToDto(WebSocketOptions? o) => o is null || o == WebSocketOptions.Default
        ? null
        : new()
        {
            Subprotocols = Omit(o.Subprotocols, ""),
            Message = Text(o.Message),
            MessageFormat = o.MessageFormat == Domain.Http.MessageFormat.Text ? null : FormatText(o.MessageFormat),
        };

    /// <summary>Maps a WebSocket DTO.</summary>
    /// <param name="d">The DTO, or <see langword="null"/>.</param>
    /// <returns>The options.</returns>
    public static WebSocketOptions FromDto(WebSocketDto? d) => d is null
        ? WebSocketOptions.Default
        : new(d.Subprotocols ?? "", d.Message?.Value ?? "", ReadFormat(d.MessageFormat));

    /// <summary>Maps Socket.IO options; <see langword="null"/> when all are defaults.</summary>
    /// <param name="o">The options.</param>
    /// <returns>The DTO, or <see langword="null"/>.</returns>
    public static SocketIoDto? ToDto(SocketIoOptions? o)
    {
        var d = SocketIoOptions.Default;
        return o is null || o == d
            ? null
            : new()
            {
                Path = Omit(o.Path, d.Path),
                Namespace = Omit(o.Namespace, d.Namespace),
                Auth = Text(o.Auth),
                Event = Omit(o.Event, ""),
                Args = Text(o.Args),
                Ack = o.Ack ? true : null,
            };
    }

    /// <summary>Maps a Socket.IO DTO.</summary>
    /// <param name="dto">The DTO, or <see langword="null"/>.</param>
    /// <returns>The options.</returns>
    public static SocketIoOptions FromDto(SocketIoDto? dto)
    {
        var d = SocketIoOptions.Default;
        return dto is null
            ? d
            : new(dto.Path ?? d.Path, dto.Namespace ?? d.Namespace, dto.Auth?.Value ?? "", dto.Event ?? "", dto.Args?.Value ?? "", dto.Ack ?? false);
    }

    /// <summary>Maps MQTT options; <see langword="null"/> when all are defaults.</summary>
    /// <param name="o">The options.</param>
    /// <returns>The DTO, or <see langword="null"/>.</returns>
    public static MqttDto? ToDto(MqttOptions? o)
    {
        var d = MqttOptions.Default;
        return o is null || o.Equals(d)
            ? null
            : new()
            {
                ClientId = Omit(o.ClientId, ""),
                Username = Omit(o.Username, ""),
                Password = Omit(o.Password, ""),
                Version = o.Version == MqttVersion.V311 ? null : "5.0",
                KeepAliveSeconds = o.KeepAliveSeconds == d.KeepAliveSeconds ? null : o.KeepAliveSeconds,
                CleanSession = o.CleanSession ? null : false,
                Subscriptions = o.Subscriptions.Count == 0
                    ? null
                    : [.. o.Subscriptions.Select(s => new MqttSubscriptionDto { Topic = s.Topic, Qos = s.Qos, Enabled = s.Enabled })],
                Topic = Omit(o.Topic, ""),
                Payload = Text(o.Payload),
                PayloadFormat = o.PayloadFormat == Domain.Http.MessageFormat.Text ? null : FormatText(o.PayloadFormat),
                Qos = o.Qos == 0 ? null : o.Qos,
                Retain = o.Retain ? true : null,
            };
    }

    /// <summary>Maps an MQTT DTO; out-of-range numbers are clamped.</summary>
    /// <param name="dto">The DTO, or <see langword="null"/>.</param>
    /// <returns>The options.</returns>
    public static MqttOptions FromDto(MqttDto? dto)
    {
        var d = MqttOptions.Default;
        return dto is null
            ? d
            : new MqttOptions(
                dto.ClientId ?? "",
                dto.Username ?? "",
                dto.Password ?? "",
                dto.Version == "5.0" ? MqttVersion.V500 : MqttVersion.V311,
                Math.Clamp(dto.KeepAliveSeconds ?? d.KeepAliveSeconds, 0, 65535),
                dto.CleanSession ?? true,
                [.. (dto.Subscriptions ?? []).Select(s => new MqttSubscription(s.Topic ?? "", Math.Clamp(s.Qos ?? 0, 0, 2), s.Enabled ?? true))],
                dto.Topic ?? "",
                dto.Payload?.Value ?? "",
                ReadFormat(dto.PayloadFormat),
                Math.Clamp(dto.Qos ?? 0, 0, 2),
                dto.Retain ?? false);
    }

    /// <summary>Maps gRPC options; <see langword="null"/> when all are defaults.</summary>
    /// <param name="o">The options.</param>
    /// <returns>The DTO, or <see langword="null"/>.</returns>
    public static GrpcDto? ToDto(GrpcOptions? o) => o is null || o.Equals(GrpcOptions.Default)
        ? null
        : new()
        {
            Source = o.Source == GrpcSchemaSource.Files ? "files" : null,
            ProtoFiles = o.ProtoFiles.Count == 0 ? null : [.. o.ProtoFiles],
            ImportPaths = o.ImportPaths.Count == 0 ? null : [.. o.ImportPaths],
            Method = Omit(o.Method, ""),
            Message = Text(o.Message),
        };

    /// <summary>Maps a gRPC DTO.</summary>
    /// <param name="d">The DTO, or <see langword="null"/>.</param>
    /// <returns>The options.</returns>
    public static GrpcOptions FromDto(GrpcDto? d) => d is null
        ? GrpcOptions.Default
        : new(
            d.Source == "files" ? GrpcSchemaSource.Files : GrpcSchemaSource.Reflection,
            [.. d.ProtoFiles ?? []],
            [.. d.ImportPaths ?? []],
            d.Method ?? "",
            d.Message?.Value ?? "");

    private static string? Omit(string value, string defaultValue) => value == defaultValue ? null : value;

    private static ScriptSourceText? Text(string value) => value.Length == 0 ? null : new ScriptSourceText(value);

    private static string FormatText(MessageFormat f) => f switch
    {
        MessageFormat.Json => "json",
        MessageFormat.Base64 => "base64",
        _ => "text",
    };

    private static MessageFormat ReadFormat(string? text) => text switch
    {
        "json" => MessageFormat.Json,
        "base64" => MessageFormat.Base64,
        _ => MessageFormat.Text,
    };
}
