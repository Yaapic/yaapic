namespace Yaapic.Domain.Http;

/// <summary>The protocol a saved request speaks.</summary>
public enum RequestProtocol
{
    /// <summary>A plain HTTP request.</summary>
    Http,

    /// <summary>A WebSocket session.</summary>
    WebSocket,

    /// <summary>A Server-Sent Events stream.</summary>
    Sse,

    /// <summary>A Socket.IO session.</summary>
    SocketIo,

    /// <summary>An MQTT session.</summary>
    Mqtt,

    /// <summary>A gRPC call.</summary>
    Grpc,
}

/// <summary>Helpers describing a <see cref="RequestProtocol"/>.</summary>
public static class RequestProtocolExtensions
{
    /// <summary>Gets the short badge shown next to a request.</summary>
    /// <param name="protocol">The protocol.</param>
    /// <returns>The badge; empty for HTTP.</returns>
    public static string Badge(this RequestProtocol protocol) => protocol switch
    {
        RequestProtocol.WebSocket => "WS",
        RequestProtocol.Sse => "SSE",
        RequestProtocol.SocketIo => "SIO",
        RequestProtocol.Mqtt => "MQTT",
        RequestProtocol.Grpc => "gRPC",
        _ => "",
    };

    /// <summary>Tells whether the protocol keeps a long-lived session.</summary>
    /// <param name="protocol">The protocol.</param>
    /// <returns><see langword="true"/> for WebSocket, SSE, Socket.IO and MQTT.</returns>
    public static bool IsSessionBased(this RequestProtocol protocol) =>
        protocol is RequestProtocol.WebSocket or RequestProtocol.Sse or RequestProtocol.SocketIo or RequestProtocol.Mqtt;

    /// <summary>Gets the product name of the protocol (not localized).</summary>
    /// <param name="protocol">The protocol.</param>
    /// <returns>The display name.</returns>
    public static string DisplayName(this RequestProtocol protocol) => protocol switch
    {
        RequestProtocol.WebSocket => "WebSocket",
        RequestProtocol.Sse => "SSE",
        RequestProtocol.SocketIo => "Socket.IO",
        RequestProtocol.Mqtt => "MQTT",
        RequestProtocol.Grpc => "gRPC",
        _ => "HTTP",
    };
}
