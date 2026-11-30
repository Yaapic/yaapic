using System.Text;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.SocketIo;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Realtime;

public class SocketIoSessionTests
{
    private const string Open = "0{\"sid\":\"eio\",\"pingInterval\":25000,\"pingTimeout\":20000}";

    private static readonly ProtocolTarget Target = new(new("https://example.test/app?x=1"), [new("X-A", "1")], TimeSpan.FromSeconds(5), []);

    private readonly FakeWebSocketConnector _connector = new();
    private readonly ManualTimeProvider _time = new(DateTimeOffset.UnixEpoch);
    private readonly MessageLog _log;
    private readonly SocketIoSession _session;

    public SocketIoSessionTests()
    {
        _log = new MessageLog(_time);
        _session = new SocketIoSession(_connector, _log, _time);
    }

    private FakeWebSocketConnection Server => _connector.Connection;

    private string[] Sent => [.. Server.Sent.Select(f => Encoding.UTF8.GetString(f.Data))];

    private string[] Lines => [.. _log.Snapshot().Select(m => m.Text ?? "<bin>")];

    private void Push(string text) => Server.Push(new RealtimeFrame(false, Encoding.UTF8.GetBytes(text)));

    private static Task WaitAsync(Func<bool> condition) => ManualTimeProvider.WaitUntilAsync(condition, "the session", CancellationToken.None);

    private async Task ConnectAsync(string ns = "/", string auth = "")
    {
        Push(Open);
        Push(ns == "/" ? "40{\"sid\":\"s1\"}" : $"40{ns},{{\"sid\":\"s1\"}}");
        await _session.ConnectAsync(Target, SocketIoOptions.Default with { Namespace = ns, Auth = auth }, CancellationToken.None);
        Assert.Equal(SessionState.Connected, _session.State);
    }

    [Fact]
    public async Task Default_namespace_handshake_sends_the_connect_packet()
    {
        await ConnectAsync();

        Assert.Equal(new("wss://example.test/socket.io/?x=1&EIO=4&transport=websocket"), _connector.Requests[0].Url);
        Assert.Equal(Target.Headers, _connector.Requests[0].Headers);
        Assert.Empty(_connector.Requests[0].Subprotocols);
        Assert.Equal(["40"], Sent);
        Assert.Equal(["Connected to https://example.test/app?x=1 in 0 ms (sid s1)"], Lines);
    }

    [Fact]
    public async Task Custom_namespace_and_auth_are_sent_in_the_connect_packet()
    {
        await ConnectAsync("/admin", "{\"token\":\"t\"}");

        Assert.Equal(["40/admin,{\"token\":\"t\"}"], Sent);
    }

    [Fact]
    public async Task An_auth_payload_that_is_not_an_object_is_refused_without_connecting()
    {
        await _session.ConnectAsync(Target, SocketIoOptions.Default with { Auth = "[1]" }, CancellationToken.None);

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Empty(_connector.Requests);
        Assert.Equal(["Could not connect: the auth payload must be a JSON object."], Lines);
    }

    [Fact]
    public async Task A_connect_error_logs_its_message_and_closes()
    {
        Push(Open);
        Push("44{\"message\":\"nope\"}");
        await _session.ConnectAsync(Target, SocketIoOptions.Default, CancellationToken.None);

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(["Could not connect: nope"], Lines);
        Assert.Equal(1000, Server.Closes[0].Code);
        Assert.Equal(1, Server.Disposals);
    }

    [Fact]
    public async Task A_ping_is_answered_with_a_pong()
    {
        await ConnectAsync();
        Push("2");

        await WaitAsync(() => Sent.Contains("3"));
    }

    [Fact]
    public async Task Silence_for_the_ping_interval_plus_timeout_ends_the_session()
    {
        await ConnectAsync();
        await _time.WaitForPendingTimersAsync(1, CancellationToken.None);
        _time.Advance(TimeSpan.FromMilliseconds(44_999));
        Assert.Equal(SessionState.Connected, _session.State);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        await WaitAsync(() => _session.State == SessionState.Disconnected);

        Assert.Equal("Connection lost: ping timeout", Lines[^1]);
        Assert.Equal(1000, Server.Closes[0].Code);
    }

    [Fact]
    public async Task Server_events_are_logged_and_acknowledged_when_they_carry_an_id()
    {
        await ConnectAsync();
        Push("42[\"hello\",{\"a\":1},2]");
        Push("4212[\"ask\"]");

        await WaitAsync(() => Lines.Length == 4);

        var messages = _log.Snapshot();
        Assert.Equal((MessageDirection.Received, "hello", "[{\"a\":1},2]"), (messages[1].Direction, messages[1].Label, messages[1].Text));
        Assert.Equal((MessageDirection.Received, "ask", "[]"), (messages[2].Direction, messages[2].Label, messages[2].Text));
        Assert.Equal("Acknowledged ask #12", Lines[3]);
        Assert.Equal("4312[]", Sent[^1]);
    }

    [Fact]
    public async Task Emit_with_and_without_ack_sends_events_and_logs_the_ack_answer()
    {
        await ConnectAsync();

        Assert.Null(await _session.EmitAsync("chat", "\"hi\"", false, CancellationToken.None));
        Assert.Null(await _session.EmitAsync("chat", "[1,2]", true, CancellationToken.None));
        Push("431[\"ok\"]");
        await WaitAsync(() => Lines.Length == 4);

        Assert.Equal(["42[\"chat\",\"hi\"]", "421[\"chat\",1,2]"], Sent[1..]);
        var messages = _log.Snapshot();
        Assert.Equal((MessageDirection.Sent, "chat", "[\"hi\"]"), (messages[1].Direction, messages[1].Label, messages[1].Text));
        Assert.Equal((MessageDirection.Sent, "chat #1", "[1,2]"), (messages[2].Direction, messages[2].Label, messages[2].Text));
        Assert.Equal((MessageDirection.Received, "ack 1", "[\"ok\"]"), (messages[3].Direction, messages[3].Label, messages[3].Text));
    }

    [Fact]
    public async Task Emit_reports_what_prevents_sending()
    {
        Assert.Equal("Not connected.", await _session.EmitAsync("a", string.Empty, false, CancellationToken.None));
        await ConnectAsync();

        Assert.Equal("Enter an event name.", await _session.EmitAsync(" ", string.Empty, false, CancellationToken.None));
        Assert.StartsWith("The arguments are not valid JSON", await _session.EmitAsync("a", "{", false, CancellationToken.None));
        Assert.Single(Sent);
    }

    [Fact]
    public async Task Binary_packets_are_ignored_and_other_namespaces_skipped()
    {
        await ConnectAsync();
        Push("451-[\"f\",{\"_placeholder\":true,\"num\":0}]");
        Push("42/other,[\"x\"]");
        Push("42[\"after\"]");

        await WaitAsync(() => Lines.Length == 3);

        Assert.Equal("Binary Socket.IO packets are not supported.", Lines[1]);
        Assert.Equal("after", _log.Snapshot()[2].Label);
    }

    [Fact]
    public async Task A_server_disconnect_ends_the_session()
    {
        await ConnectAsync();
        Push("41");

        await WaitAsync(() => _session.State == SessionState.Disconnected);

        Assert.Equal("Disconnected by the server", Lines[^1]);
        Assert.Equal(1000, Server.Closes[0].Code);
    }

    [Theory]
    [InlineData("/", "41")]
    [InlineData("/admin", "41/admin,")]
    public async Task A_user_disconnect_sends_the_packet_then_closes_with_1000(string ns, string expected)
    {
        await ConnectAsync(ns);

        await _session.DisconnectAsync();

        Assert.Equal(expected, Sent[^1]);
        Assert.Equal(1000, Server.Closes[0].Code);
        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal("Disconnected", Lines[^1]);
    }
}
