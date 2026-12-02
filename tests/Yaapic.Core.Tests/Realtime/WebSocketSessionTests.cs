using System.Text;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Realtime;

public class WebSocketSessionTests
{
    private static readonly ProtocolTarget Target = new(new("wss://example.test/ws"), [new("X-A", "1")], TimeSpan.FromSeconds(5), []);

    private readonly FakeWebSocketConnector _connector = new();
    private readonly ManualTimeProvider _time = new(DateTimeOffset.UnixEpoch);
    private readonly MessageLog _log;
    private readonly WebSocketSession _session;
    private readonly List<SessionState> _states = [];

    public WebSocketSessionTests()
    {
        _log = new MessageLog(_time);
        _session = new WebSocketSession(_connector, _log, _time);
        _session.StateChanged += (_, _) => _states.Add(_session.State);
    }

    private static RealtimeFrame Text(string s) => new(false, Encoding.UTF8.GetBytes(s));

    private string[] Lines => [.. _log.Snapshot().Select(m => m.Text ?? "<bin>")];

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task Connect_success_logs_the_line_and_passes_subprotocols()
    {
        await _session.ConnectAsync(Target, " chat, ,v2 ", CancellationToken.None);

        Assert.Equal(SessionState.Connected, _session.State);
        Assert.Equal(["chat", "v2"], _connector.Requests[0].Subprotocols);
        Assert.Equal(Target.Headers, _connector.Requests[0].Headers);
        Assert.Equal(["Connected to wss://example.test/ws in 0 ms"], Lines);
        Assert.Equal([SessionState.Connecting, SessionState.Connected], _states);
    }

    [Fact]
    public async Task Connect_logs_unresolved_names_skipped_headers_and_the_subprotocol()
    {
        _connector.Connection.Subprotocol = "chat";
        _connector.Connection.SkippedHeaders = ["Host"];
        await _session.ConnectAsync(Target with { Unresolved = ["a", "b"] }, "chat", CancellationToken.None);

        Assert.Equal(
            [
                "Unresolved variables: a, b",
                "Header Host was not sent: the WebSocket handshake sets it.",
                "Connected to wss://example.test/ws in 0 ms (subprotocol chat)",
            ],
            Lines);
    }

    [Fact]
    public async Task Connect_failure_goes_back_to_disconnected_with_the_http_status()
    {
        _connector.ConnectError = new RealtimeConnectException("refused", 403);
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(["Could not connect: refused (HTTP 403)"], Lines);
        Assert.Equal([SessionState.Connecting, SessionState.Disconnected], _states);

        _connector.ConnectError = new RealtimeConnectException("down");
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        Assert.Equal("Could not connect: down", Lines[^1]);
    }

    [Fact]
    public async Task Connect_is_ignored_unless_disconnected()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);

        Assert.Single(_connector.Requests);
    }

    [Fact]
    public async Task Received_frames_are_logged_as_text_binary_or_invalid_utf8_binary()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        _connector.Connection.Push(Text("hello"));
        _connector.Connection.Push(new RealtimeFrame(true, [1, 2]));
        _connector.Connection.Push(new RealtimeFrame(false, [0xFF, 0xFE]));
        await WaitAsync(() => _log.Snapshot().Count == 4);

        var messages = _log.Snapshot().Skip(1).ToArray();
        Assert.All(messages, m => Assert.Equal(MessageDirection.Received, m.Direction));
        Assert.Equal("hello", messages[0].Text);
        Assert.Equal([1, 2], messages[1].Binary);
        Assert.Equal([0xFF, 0xFE], messages[2].Binary);
    }

    [Fact]
    public async Task Send_text_json_and_base64_are_logged_as_sent()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);

        Assert.Null(await _session.SendAsync("plain", MessageFormat.Text, CancellationToken.None));
        Assert.Null(await _session.SendAsync("{\"a\":1}", MessageFormat.Json, CancellationToken.None));
        Assert.Null(await _session.SendAsync("AQI=", MessageFormat.Base64, CancellationToken.None));

        var sent = _connector.Connection.Sent;
        Assert.False(sent[0].IsBinary);
        Assert.Equal("{\"a\":1}", Encoding.UTF8.GetString(sent[1].Data));
        Assert.True(sent[2].IsBinary);
        Assert.Equal([1, 2], sent[2].Data);
        var messages = _log.Snapshot().Skip(1).ToArray();
        Assert.All(messages, m => Assert.Equal(MessageDirection.Sent, m.Direction));
        Assert.Equal([1, 2], messages[2].Binary);
    }

    [Fact]
    public async Task Invalid_json_is_returned_and_nothing_is_sent_or_logged()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);

        var error = await _session.SendAsync("{", MessageFormat.Json, CancellationToken.None);

        Assert.StartsWith("The message is not valid JSON", error, StringComparison.Ordinal);
        Assert.Empty(_connector.Connection.Sent);
        Assert.Single(_log.Snapshot());
    }

    [Fact]
    public async Task Send_while_disconnected_is_refused()
    {
        var error = await _session.SendAsync("x", MessageFormat.Text, CancellationToken.None);

        Assert.Equal("Not connected.", error);
        Assert.Empty(_log.Snapshot());
    }

    [Fact]
    public async Task Server_close_is_logged_and_disconnects()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        _connector.Connection.PushClose(1001, "going away");
        await WaitAsync(() => _session.State == SessionState.Disconnected);

        Assert.Equal("Closed by the server: 1001 going away", Lines[^1]);
        Assert.Equal(1, _connector.Connection.Disposals);
        Assert.Equal([SessionState.Connecting, SessionState.Connected, SessionState.Disconnected], _states);
    }

    [Fact]
    public async Task Too_big_closes_with_1009()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        _connector.Connection.PushTooBig();
        await WaitAsync(() => _session.State == SessionState.Disconnected);

        Assert.Equal("Message too big", Lines[^1]);
        Assert.Equal([(1009, "Message too big")], _connector.Connection.Closes);
    }

    [Fact]
    public async Task Receive_exception_logs_connection_lost()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        _connector.Connection.Fail(new IOException("reset"));
        await WaitAsync(() => _session.State == SessionState.Disconnected);

        Assert.Equal("Connection lost: reset", Lines[^1]);
    }

    [Fact]
    public async Task User_disconnect_sends_1000_and_goes_through_disconnecting()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        await _session.DisconnectAsync();

        Assert.Equal([(1000, "Normal closure")], _connector.Connection.Closes);
        Assert.Equal("Disconnected", Lines[^1]);
        Assert.Equal(1, _connector.Connection.Disposals);
        Assert.Equal(
            [SessionState.Connecting, SessionState.Connected, SessionState.Disconnecting, SessionState.Disconnected], _states);
        Assert.DoesNotContain(Lines, l => l.StartsWith("Closed by the server", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Disconnect_aborts_a_hanging_close_after_five_seconds()
    {
        _connector.Connection.CloseHangs = true;
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        var disconnect = _session.DisconnectAsync();
        await _time.WaitForPendingTimersAsync(1, CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(5));
        await disconnect;

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(1, _connector.Connection.Disposals);
    }

    [Fact]
    public async Task Dispose_while_connected_disconnects_silently()
    {
        await _session.ConnectAsync(Target, string.Empty, CancellationToken.None);
        await _session.DisposeAsync();

        Assert.Equal(1, _connector.Connection.Disposals);
        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Single(_log.Snapshot());
    }
}
