using Yaapic.Domain.Http;

namespace Yaapic.Core.Realtime.WebSockets;

/// <summary>What a connector needs to open a WebSocket.</summary>
/// <param name="Url">The <c>ws</c> or <c>wss</c> URL.</param>
/// <param name="Headers">The handshake headers.</param>
/// <param name="Subprotocols">The subprotocols to offer.</param>
/// <param name="ConnectTimeout">The connection timeout.</param>
public sealed record WebSocketConnectRequest(
    Uri Url, IReadOnlyList<KeyValueEntry> Headers, IReadOnlyList<string> Subprotocols, TimeSpan ConnectTimeout);

/// <summary>One WebSocket message; text frames carry UTF-8 bytes.</summary>
/// <param name="IsBinary">Whether the frame is a binary frame.</param>
/// <param name="Data">The payload.</param>
public sealed record RealtimeFrame(bool IsBinary, byte[] Data);

/// <summary>The outcome of one receive: a frame, or the end of the connection.</summary>
/// <param name="Frame">The frame, or null when the connection ended.</param>
/// <param name="CloseCode">The close code sent by the server.</param>
/// <param name="CloseReason">The close reason sent by the server.</param>
/// <param name="TooBig">Whether a message exceeded the connector's size limit.</param>
public sealed record WebSocketReceive(RealtimeFrame? Frame, int? CloseCode, string? CloseReason, bool TooBig);

/// <summary>Opens WebSocket connections.</summary>
public interface IWebSocketConnector
{
    /// <summary>Opens a connection.</summary>
    /// <param name="request">What to connect to.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The open connection.</returns>
    /// <exception cref="RealtimeConnectException">The connection could not be opened.</exception>
    Task<IWebSocketConnection> ConnectAsync(WebSocketConnectRequest request, CancellationToken ct);
}

/// <summary>An open WebSocket connection.</summary>
public interface IWebSocketConnection : IAsyncDisposable
{
    /// <summary>Gets the subprotocol the server selected, if any.</summary>
    string? Subprotocol { get; }

    /// <summary>Gets the requested headers the handshake could not send.</summary>
    IReadOnlyList<string> SkippedHeaders { get; }

    /// <summary>Sends a frame.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the frame was sent.</returns>
    Task SendAsync(RealtimeFrame frame, CancellationToken ct);

    /// <summary>Waits for the next frame or the end of the connection.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The frame or the close.</returns>
    /// <exception cref="IOException">The connection broke.</exception>
    Task<WebSocketReceive> ReceiveAsync(CancellationToken ct);

    /// <summary>Starts the closing handshake.</summary>
    /// <param name="code">The close code.</param>
    /// <param name="reason">The close reason.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the handshake ended.</returns>
    Task CloseAsync(int code, string reason, CancellationToken ct);
}
