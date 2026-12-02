using System.Text;
using Yaapic.Core.Http;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests.Protocols;

public sealed class WebSocketAndSseSessionTests
{
    private readonly FakeWebSocketConnector _ws = new();
    private readonly FakeSseConnector _sse = new();
    private readonly FakeVariableScopeProvider _scopes = new()
    {
        Scopes = new VariableScopes(new EnvironmentDefinition(Guid.NewGuid(), "dev", [new KeyValueEntry("name", "bob"), new KeyValueEntry("proto", "chat")]), [], []),
    };

    private RequestEditorViewModel Editor(HttpRequestDefinition definition)
    {
        var services = new ProtocolServices(
            _ws, _sse, new FakeMqttConnector(), new FakeGrpcInvoker(), new InMemoryProtoSourceReader(),
            new FakeRequestAuthenticator(), TimeProvider.System, "");
        return RequestEditorViewModel.FromDefinition(
            definition,
            new RequestSender(new FakeHttpTransport((_, _) => throw new NotSupportedException())),
            _scopes,
            protocols: new ProtocolSessionFactory(services, new FakeDialogService()));
    }

    private (RequestEditorViewModel Editor, WebSocketSessionViewModel Session) WebSocket(string url = "wss://example.test/ws", WebSocketOptions? options = null)
    {
        var editor = Editor(HttpRequestDefinition.Create("ws", RequestProtocol.WebSocket) with { Url = url, WebSocket = options ?? WebSocketOptions.Default });
        return (editor, Assert.IsType<WebSocketSessionViewModel>(editor.Session));
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !Holds(condition); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(Holds(condition));
    }

    // Receivers append to Log.Rows off the test thread (no SynchronizationContext), so a read can race a mutation: treat it as not yet true.
    private static bool Holds(Func<bool> condition)
    {
        try
        {
            return condition();
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    [Fact]
    public async Task Connect_and_disconnect_update_the_state_and_the_button()
    {
        var (editor, session) = WebSocket();

        Assert.Equal("Disconnected", session.StateText);
        Assert.Equal("Connect", session.PrimaryText);
        await session.PrimaryCommand.ExecuteAsync(null);

        Assert.Equal("Connected", session.StateText);
        Assert.Equal("Disconnect", session.PrimaryText);
        Assert.True(session.IsActive);
        Assert.False(editor.ProtocolPickerEnabled);

        await session.PrimaryCommand.ExecuteAsync(null);

        Assert.Equal("Disconnected", session.StateText);
        Assert.False(session.IsActive);
        Assert.True(editor.ProtocolPickerEnabled);
    }

    [Fact]
    public async Task A_target_that_cannot_be_resolved_is_logged_and_stays_disconnected()
    {
        var definition = HttpRequestDefinition.Create("ws", RequestProtocol.WebSocket) with
        {
            Url = "wss://example.test/ws",
            Auth = RequestAuth.None with { Kind = AuthKind.Digest },
        };
        var editor = Editor(definition);
        var session = Assert.IsType<WebSocketSessionViewModel>(editor.Session);

        await session.PrimaryCommand.ExecuteAsync(null);

        Assert.False(session.IsActive);
        Assert.Empty(_ws.Requests);
        Assert.StartsWith("Could not connect: ", Assert.Single(session.Log.Rows).Message.Text);
    }

    [Fact]
    public async Task Subprotocols_are_resolved_and_passed_at_connect()
    {
        var (_, session) = WebSocket(options: new("{{proto}}, json", "", MessageFormat.Text));

        await session.PrimaryCommand.ExecuteAsync(null);

        Assert.Equal(["chat", "json"], _ws.Requests[0].Subprotocols);
    }

    [Fact]
    public async Task Send_resolves_known_variables_and_logs_unknown_ones()
    {
        var (_, session) = WebSocket();
        await session.PrimaryCommand.ExecuteAsync(null);
        session.Message = "hi {{name}} {{nobody}}";

        await session.SendCommand.ExecuteAsync(null);

        Assert.Equal("", session.ComposerError);
        Assert.Equal("hi bob {{nobody}}", Encoding.UTF8.GetString(_ws.Connection.Sent[0].Data));
        Assert.Contains(session.Log.Rows, r => r.Message.Text!.Contains("nobody", StringComparison.Ordinal) && r.Message.Direction == MessageDirection.System);
    }

    [Theory]
    [InlineData(MessageFormat.Json, "{nope")]
    [InlineData(MessageFormat.Base64, "***")]
    public async Task Invalid_payloads_set_the_composer_error_until_the_next_edit(MessageFormat format, string text)
    {
        var (_, session) = WebSocket();
        await session.PrimaryCommand.ExecuteAsync(null);
        session.MessageFormat = format;
        session.Message = text;

        await session.SendCommand.ExecuteAsync(null);

        Assert.NotEqual("", session.ComposerError);
        Assert.Empty(_ws.Connection.Sent);

        session.Message += "x";
        Assert.Equal("", session.ComposerError);
    }

    [Fact]
    public async Task Send_is_disabled_while_disconnected_or_empty()
    {
        var (_, session) = WebSocket();
        session.Message = "x";
        Assert.False(session.SendCommand.CanExecute(null));

        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.True(session.SendCommand.CanExecute(null));

        session.Message = "";
        Assert.False(session.SendCommand.CanExecute(null));
    }

    [Fact]
    public async Task Options_round_trip_through_the_editor_definition_and_raise_changed()
    {
        var (editor, session) = WebSocket(options: new("a", "m", MessageFormat.Json));
        var changed = 0;
        session.Changed += (_, _) => changed++;

        Assert.Equal(new("a", "m", MessageFormat.Json), editor.ToDefinition().WebSocket);
        session.Subprotocols = "b";
        session.MessageFormat = MessageFormat.Base64;

        Assert.Equal(new("b", "m", MessageFormat.Base64), editor.ToDefinition().WebSocket);
        Assert.Equal(2, changed);
        await editor.DisposeAsync();
    }

    [Fact]
    public async Task Received_messages_appear_in_the_log()
    {
        var (_, session) = WebSocket();
        await session.PrimaryCommand.ExecuteAsync(null);

        _ws.Connection.Push(new RealtimeFrame(false, Encoding.UTF8.GetBytes("pong")));

        await WaitAsync(() => session.Log.Rows.Any(r => r.Message.Text == "pong"));
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Sse_connects_shows_the_last_event_id_and_has_no_options()
    {
        var definition = HttpRequestDefinition.Create("sse", RequestProtocol.Sse) with { Url = "https://example.test/events" };
        var editor = Editor(definition);
        var session = Assert.IsType<SseSessionViewModel>(editor.Session);
        Assert.Equal("", session.LastEventIdText);

        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.Equal("Connected", session.StateText);
        Assert.False(editor.ProtocolPickerEnabled);

        _sse.Feed("id: 7\ndata: hello\n\n");
        await WaitAsync(() => session.LastEventIdText == "Last event id: 7");
        Assert.Contains(session.Log.Rows, r => r.Message.Text == "hello");
        var saved = editor.ToDefinition();
        Assert.Null(saved.WebSocket);
        Assert.Equal(RequestProtocol.Sse, saved.Protocol);

        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.False(session.IsActive);
    }
}
