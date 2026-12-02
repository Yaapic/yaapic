namespace Yaapic.ViewModels.Protocols;

/// <summary>The kind of request offered by the "New..." menus and the palette.</summary>
public enum NewRequestChoice
{
    /// <summary>A plain HTTP request.</summary>
    Http,

    /// <summary>A GraphQL request.</summary>
    GraphQl,

    /// <summary>A SOAP request.</summary>
    Soap,

    /// <summary>A WebSocket session.</summary>
    WebSocket,

    /// <summary>A Socket.IO session.</summary>
    SocketIo,

    /// <summary>A Server-Sent Events stream.</summary>
    Sse,

    /// <summary>An MQTT session.</summary>
    Mqtt,

    /// <summary>A gRPC call.</summary>
    Grpc,
}
