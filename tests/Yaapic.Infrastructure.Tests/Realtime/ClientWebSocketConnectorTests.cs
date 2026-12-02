using System.Net;
using System.Net.WebSockets;
using Yaapic.Core.Certificates;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Realtime;

namespace Yaapic.Infrastructure.Tests.Realtime;

public sealed class ClientWebSocketConnectorTests : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly int _port = TestPorts.Next();
    private readonly CancellationTokenSource _stop = new();
    private readonly List<Task> _handlers = [];
    private Func<HttpListenerContext, Task> _handler = _ => Task.CompletedTask;

    public ClientWebSocketConnectorTests()
    {
        _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
        _listener.Start();
        _handlers.Add(Task.Run(AcceptAsync));
    }

    private Uri Url => new($"ws://127.0.0.1:{_port}/");

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Close();
        Task[] pending;
        lock (_handlers)
        {
            pending = [.. _handlers];
        }

        try
        {
            Task.WaitAll(pending, TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // Handlers fail when the listener closes under them.
        }

        _stop.Dispose();
    }

    [Fact]
    public async Task Text_and_binary_echo()
    {
        _handler = EchoAsync;
        await using var connection = await ConnectAsync();
        await connection.SendAsync(new RealtimeFrame(false, "hello"u8.ToArray()), TestContext.Current.CancellationToken);
        var text = await connection.ReceiveAsync(TestContext.Current.CancellationToken);
        await connection.SendAsync(new RealtimeFrame(true, [1, 2, 3]), TestContext.Current.CancellationToken);
        var binary = await connection.ReceiveAsync(TestContext.Current.CancellationToken);

        Assert.False(text.Frame!.IsBinary);
        Assert.Equal("hello"u8.ToArray(), text.Frame.Data);
        Assert.True(binary.Frame!.IsBinary);
        Assert.Equal(new byte[] { 1, 2, 3 }, binary.Frame.Data);
    }

    [Fact]
    public async Task A_message_sent_in_fragments_is_assembled()
    {
        var payload = new byte[70 * 1024];
        Random.Shared.NextBytes(payload);
        _handler = async context =>
        {
            var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
            for (var offset = 0; offset < payload.Length; offset += 10_000)
            {
                var count = Math.Min(10_000, payload.Length - offset);
                await ws.SendAsync(payload.AsMemory(offset, count), WebSocketMessageType.Binary, offset + count == payload.Length, _stop.Token);
            }

            await ws.ReceiveAsync(new byte[16], _stop.Token);
        };
        await using var connection = await ConnectAsync();

        var received = await connection.ReceiveAsync(TestContext.Current.CancellationToken);

        Assert.Equal(payload, received.Frame!.Data);
    }

    [Fact]
    public async Task A_message_over_the_cap_reports_too_big()
    {
        _handler = async context =>
        {
            var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
            await ws.SendAsync(new byte[50_000], WebSocketMessageType.Binary, true, _stop.Token);
            await ws.ReceiveAsync(new byte[16], _stop.Token);
        };
        await using var connection = await new ClientWebSocketConnector(new NoCertificates(), 1000).ConnectAsync(Request(), TestContext.Current.CancellationToken);

        var received = await connection.ReceiveAsync(TestContext.Current.CancellationToken);

        Assert.True(received.TooBig);
        Assert.Null(received.Frame);
    }

    [Fact]
    public async Task Subprotocol_is_negotiated()
    {
        _handler = async context =>
        {
            var ws = (await context.AcceptWebSocketAsync("json")).WebSocket;
            await ws.ReceiveAsync(new byte[16], _stop.Token);
        };
        await using var connection = await ConnectAsync(subprotocols: ["chat", "json"]);

        Assert.Equal("json", connection.Subprotocol);
    }

    [Fact]
    public async Task Custom_header_is_sent_and_reserved_ones_are_skipped()
    {
        string? custom = null;
        string? upgrade = null;
        _handler = async context =>
        {
            custom = context.Request.Headers["X-Test"];
            upgrade = context.Request.Headers["Upgrade"];
            var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
            await ws.ReceiveAsync(new byte[16], _stop.Token);
        };
        await using var connection = await ConnectAsync(headers: [new("X-Test", "abc"), new("upgrade", "h2c"), new("Sec-WebSocket-Protocol", "x")]);

        Assert.Equal("abc", custom);
        Assert.Equal("websocket", upgrade);
        Assert.Equal(["upgrade", "Sec-WebSocket-Protocol"], connection.SkippedHeaders);
    }

    [Fact]
    public async Task Refused_handshake_reports_the_status()
    {
        _handler = context =>
        {
            context.Response.StatusCode = 403;
            context.Response.Close();
            return Task.CompletedTask;
        };

        var e = await Assert.ThrowsAsync<RealtimeConnectException>(() => ConnectAsync());

        Assert.Equal(403, e.HttpStatus);
    }

    [Fact]
    public async Task Server_close_reports_code_and_reason()
    {
        _handler = async context =>
        {
            var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
            await ws.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, "bye", _stop.Token);
            await ws.ReceiveAsync(new byte[16], _stop.Token);
        };
        await using var connection = await ConnectAsync();

        var received = await connection.ReceiveAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1008, received.CloseCode);
        Assert.Equal("bye", received.CloseReason);
    }

    [Fact]
    public async Task Client_close_reaches_the_server()
    {
        var closed = new TaskCompletionSource<WebSocketCloseStatus?>();
        _handler = async context =>
        {
            var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
            await ws.ReceiveAsync(new byte[16], _stop.Token);
            closed.SetResult(ws.CloseStatus);
        };
        await using var connection = await ConnectAsync();

        _ = connection.CloseAsync(1000, "Normal closure", TestContext.Current.CancellationToken);

        Assert.Equal(WebSocketCloseStatus.NormalClosure, await closed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Connect_times_out_when_the_server_never_answers()
    {
        _handler = _ => Task.Delay(Timeout.Infinite, _stop.Token);

        var e = await Assert.ThrowsAsync<RealtimeConnectException>(() => ConnectAsync(timeout: TimeSpan.FromMilliseconds(300)));

        Assert.Null(e.HttpStatus);
        Assert.StartsWith("Timed out", e.Message, StringComparison.Ordinal);
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            lock (_handlers)
            {
                _handlers.Add(Task.Run(async () =>
                {
                    try
                    {
                        await _handler(context);
                    }
                    catch (Exception e) when (e is WebSocketException or OperationCanceledException or HttpListenerException or IOException)
                    {
                        // The client went away.
                    }
                }));
            }
        }
    }

    private async Task EchoAsync(HttpListenerContext context)
    {
        var ws = (await context.AcceptWebSocketAsync(null)).WebSocket;
        var buffer = new byte[4096];
        while (true)
        {
            var result = await ws.ReceiveAsync(buffer, _stop.Token);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return;
            }

            await ws.SendAsync(buffer.AsMemory(0, result.Count), result.MessageType, result.EndOfMessage, _stop.Token);
        }
    }

    private WebSocketConnectRequest Request(IReadOnlyList<KeyValueEntry>? headers = null, IReadOnlyList<string>? subprotocols = null, TimeSpan? timeout = null) =>
        new(Url, headers ?? [], subprotocols ?? [], timeout ?? TimeSpan.FromSeconds(10));

    private Task<IWebSocketConnection> ConnectAsync(
        IReadOnlyList<KeyValueEntry>? headers = null, IReadOnlyList<string>? subprotocols = null, TimeSpan? timeout = null) =>
        new ClientWebSocketConnector(new NoCertificates()).ConnectAsync(Request(headers, subprotocols, timeout), TestContext.Current.CancellationToken);

    private sealed class NoCertificates : IClientCertificateProvider
    {
        public Task<ClientCertificateLookup> FindAsync(Uri url, CancellationToken ct) => Task.FromResult(new ClientCertificateLookup(null, null, null));
    }
}
