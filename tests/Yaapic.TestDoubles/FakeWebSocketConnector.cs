using System.Threading.Channels;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.WebSockets;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="IWebSocketConnector"/> that hands out one scripted <see cref="FakeWebSocketConnection"/>.</summary>
public sealed class FakeWebSocketConnector : IWebSocketConnector
{
    /// <summary>Gets the connection every successful connect returns; the test scripts it.</summary>
    public FakeWebSocketConnection Connection { get; } = new();

    /// <summary>Gets or sets the error the next connect throws.</summary>
    public RealtimeConnectException? ConnectError { get; set; }

    /// <summary>Gets the requests received, in order.</summary>
    public List<WebSocketConnectRequest> Requests { get; } = [];

    /// <inheritdoc />
    public Task<IWebSocketConnection> ConnectAsync(WebSocketConnectRequest request, CancellationToken ct)
    {
        Requests.Add(request);
        return ConnectError is { } error ? Task.FromException<IWebSocketConnection>(error) : Task.FromResult<IWebSocketConnection>(Connection);
    }
}

/// <summary>A scripted <see cref="IWebSocketConnection"/>: the test pushes what the server sends and reads what the client sent.</summary>
public sealed class FakeWebSocketConnection : IWebSocketConnection
{
    private readonly Channel<object> _incoming = Channel.CreateUnbounded<object>();

    /// <inheritdoc />
    public string? Subprotocol { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<string> SkippedHeaders { get; set; } = [];

    /// <summary>Gets the frames the client sent.</summary>
    public List<RealtimeFrame> Sent { get; } = [];

    /// <summary>Gets the close calls the client made.</summary>
    public List<(int Code, string Reason)> Closes { get; } = [];

    /// <summary>Gets the number of disposals.</summary>
    public int Disposals { get; private set; }

    /// <summary>Gets or sets whether <see cref="CloseAsync"/> never completes unless cancelled.</summary>
    public bool CloseHangs { get; set; }

    /// <summary>Queues a frame the server sends.</summary>
    /// <param name="frame">The frame.</param>
    public void Push(RealtimeFrame frame) => _incoming.Writer.TryWrite(new WebSocketReceive(frame, null, null, false));

    /// <summary>Queues a close sent by the server.</summary>
    /// <param name="code">The close code.</param>
    /// <param name="reason">The close reason.</param>
    public void PushClose(int code, string reason) => _incoming.Writer.TryWrite(new WebSocketReceive(null, code, reason, false));

    /// <summary>Queues a too-big signal.</summary>
    public void PushTooBig() => _incoming.Writer.TryWrite(new WebSocketReceive(null, null, null, true));

    /// <summary>Makes the pending and next receive throw.</summary>
    /// <param name="error">The exception.</param>
    public void Fail(Exception error) => _incoming.Writer.TryWrite(error);

    /// <inheritdoc />
    public Task SendAsync(RealtimeFrame frame, CancellationToken ct)
    {
        Sent.Add(frame);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<WebSocketReceive> ReceiveAsync(CancellationToken ct)
    {
        var item = await _incoming.Reader.ReadAsync(ct).ConfigureAwait(false);
        return item is Exception e ? throw e : (WebSocketReceive)item;
    }

    /// <inheritdoc />
    public async Task CloseAsync(int code, string reason, CancellationToken ct)
    {
        Closes.Add((code, reason));
        if (CloseHangs)
        {
            await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
        }

        PushClose(code, reason);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}
