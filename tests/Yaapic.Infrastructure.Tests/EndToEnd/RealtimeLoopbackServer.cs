using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>
/// A loopback server for the realtime end-to-end tests: <c>/ws/echo</c> (WebSocket echo), <c>/sse</c> (three events, then the stream ends),
/// <c>/socket.io/</c> (a scripted Engine.IO v4 / Socket.IO v5 server with the <c>/admin</c> namespace) and a 404 for anything else.
/// </summary>
internal sealed class RealtimeLoopbackServer : IDisposable
{
    /// <summary>The token the <c>/admin</c> namespace accepts.</summary>
    public const string AdminToken = "secret";

    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentBag<Task> _handlers = [];
    private int _pongs;
    private int _wsClosed;

    public RealtimeLoopbackServer()
    {
        BaseUrl = $"http://127.0.0.1:{TestPorts.Next()}";
        _listener.Prefixes.Add(BaseUrl + "/");
        _listener.Start();
        _handlers.Add(Task.Run(AcceptAsync));
    }

    public string BaseUrl { get; }

    /// <summary>Gets the headers and offered subprotocols of every WebSocket handshake on <c>/ws/echo</c>.</summary>
    public ConcurrentQueue<(Dictionary<string, string> Headers, string Offered)> Handshakes { get; } = new();

    /// <summary>Gets the number of <c>/ws/echo</c> connections the server saw end.</summary>
    public int WsClosed => Volatile.Read(ref _wsClosed);

    /// <summary>Gets the <c>Last-Event-ID</c> header (or null) of every <c>/sse</c> request.</summary>
    public ConcurrentQueue<string?> SseLastEventIds { get; } = new();

    /// <summary>Gets the raw <c>42</c> packets the Socket.IO endpoint received.</summary>
    public ConcurrentQueue<string> IoEvents { get; } = new();

    /// <summary>Gets the number of Engine.IO pongs the Socket.IO endpoint received.</summary>
    public int Pongs => Volatile.Read(ref _pongs);

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Close();
        try
        {
            Task.WaitAll([.. _handlers], TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // Handlers fail when the listener closes under them.
        }

        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            _handlers.Add(Task.Run(() => HandleAsync(context)));
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        try
        {
            switch (context.Request.Url!.AbsolutePath)
            {
                case "/ws/echo":
                    await EchoAsync(context);
                    break;
                case "/sse":
                    await SseAsync(context);
                    break;
                case "/socket.io/":
                    await SocketIoAsync(context);
                    break;
                default:
                    context.Response.StatusCode = 404;
                    await context.Response.OutputStream.WriteAsync("no such stream"u8.ToArray(), _stop.Token);
                    context.Response.Close();
                    break;
            }
        }
        catch (Exception ex) when (ex is HttpListenerException or WebSocketException or IOException or OperationCanceledException or ObjectDisposedException)
        {
            // The client or the test went away.
        }
    }

    private async Task EchoAsync(HttpListenerContext context)
    {
        var headers = context.Request.Headers.AllKeys.Where(k => k is not null).ToDictionary(k => k!, k => context.Request.Headers[k]!, StringComparer.OrdinalIgnoreCase);
        var offered = context.Request.Headers["Sec-WebSocket-Protocol"] ?? "";
        Handshakes.Enqueue((headers, offered));
        var chosen = offered.Split(',', StringSplitOptions.TrimEntries).Contains("json") ? "json" : null;
        var ws = (await context.AcceptWebSocketAsync(chosen)).WebSocket;
        var buffer = new byte[8192];
        try
        {
            while (true)
            {
                var received = await ws.ReceiveAsync(buffer, _stop.Token);
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", _stop.Token);
                    return;
                }

                await ws.SendAsync(buffer.AsMemory(0, received.Count), received.MessageType, received.EndOfMessage, _stop.Token);
            }
        }
        finally
        {
            Interlocked.Increment(ref _wsClosed);
        }
    }

    private async Task SseAsync(HttpListenerContext context)
    {
        var last = context.Request.Headers["Last-Event-ID"];
        SseLastEventIds.Enqueue(last);
        context.Response.ContentType = "text/event-stream";
        context.Response.SendChunked = true;
        var body = last is null
            ? "id: 1\nevent: alpha\ndata: one\n\nid: 2\nevent: beta\ndata: two\n\nid: 3\nevent: gamma\ndata: three\n\n"
            : "id: 4\nevent: resume\ndata: again\n\n";
        await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body), _stop.Token);
        await context.Response.OutputStream.FlushAsync(_stop.Token);
        context.Response.Close();
    }

    private async Task SocketIoAsync(HttpListenerContext context)
    {
        var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
        using var sendGate = new SemaphoreSlim(1, 1);
        async Task SendAsync(string text)
        {
            await sendGate.WaitAsync(_stop.Token);
            try
            {
                await ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, _stop.Token);
            }
            finally
            {
                sendGate.Release();
            }
        }

        await SendAsync("""0{"sid":"eio-1","upgrades":[],"pingInterval":200,"pingTimeout":1000,"maxPayload":1000000}""");
        using var pingCts = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var pings = Task.Run(async () =>
        {
            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
                while (await timer.WaitForNextTickAsync(pingCts.Token))
                {
                    await SendAsync("2");
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or ObjectDisposedException)
            {
                // The connection ended.
            }
        }, CancellationToken.None);
        try
        {
            while (await ReceiveTextAsync(ws) is { } text)
            {
                if (text == "3")
                {
                    Interlocked.Increment(ref _pongs);
                }
                else if (text.StartsWith("40/admin", StringComparison.Ordinal))
                {
                    await SendAsync(TokenOf(text) == AdminToken ? """40/admin,{"sid":"nsp-1"}""" : """44/admin,{"message":"bad token"}""");
                }
                else if (text.StartsWith("42/admin,", StringComparison.Ordinal))
                {
                    IoEvents.Enqueue(text);
                    await EchoEventAsync(text, SendAsync);
                }
            }
        }
        finally
        {
            await pingCts.CancelAsync();
            await pings;
        }
    }

    private static string? TokenOf(string connectPacket)
    {
        var comma = connectPacket.IndexOf(',', StringComparison.Ordinal);
        if (comma < 0)
        {
            return null;
        }

        using var doc = JsonDocument.Parse(connectPacket[(comma + 1)..]);
        return doc.RootElement.TryGetProperty("token", out var token) ? token.GetString() : null;
    }

    // "42/admin,<id?>[name, args...]" is echoed as "42/admin,[echo:name, args...]"; an id is acknowledged with "43/admin,<id>[\"ok\"]".
    private static async Task EchoEventAsync(string packet, Func<string, Task> send)
    {
        var body = packet["42/admin,".Length..];
        var digits = body.TakeWhile(char.IsAsciiDigit).Count();
        using var doc = JsonDocument.Parse(body[digits..]);
        var items = doc.RootElement.EnumerateArray().Select(e => e.GetRawText()).ToList();
        items[0] = "\"echo:" + doc.RootElement[0].GetString() + "\"";
        await send($"42/admin,[{string.Join(',', items)}]");
        if (digits > 0)
        {
            await send($"43/admin,{body[..digits]}[\"ok\"]");
        }
    }

    private async Task<string?> ReceiveTextAsync(WebSocket ws)
    {
        var buffer = new byte[8192];
        using var message = new MemoryStream();
        WebSocketReceiveResult received;
        do
        {
            received = await ws.ReceiveAsync(buffer, _stop.Token);
            if (received.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            message.Write(buffer, 0, received.Count);
        }
        while (!received.EndOfMessage);
        return Encoding.UTF8.GetString(message.ToArray());
    }
}
