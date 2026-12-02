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

public sealed class SocketIoSessionTests
{
    private const string Open = "0{\"sid\":\"eio\",\"pingInterval\":25000,\"pingTimeout\":20000}";

    private readonly FakeWebSocketConnector _ws = new();
    private readonly FakeVariableScopeProvider _scopes = new()
    {
        Scopes = new VariableScopes(new EnvironmentDefinition(Guid.NewGuid(), "dev", [new KeyValueEntry("ev", "chat"), new KeyValueEntry("tok", "t1")]), [], []),
    };

    private (RequestEditorViewModel Editor, SocketIoSessionViewModel Session) Create(SocketIoOptions? options = null)
    {
        var services = new ProtocolServices(
            _ws, new FakeSseConnector(), new FakeMqttConnector(), new FakeGrpcInvoker(), new InMemoryProtoSourceReader(),
            new FakeRequestAuthenticator(), TimeProvider.System, "");
        var editor = RequestEditorViewModel.FromDefinition(
            HttpRequestDefinition.Create("sio", RequestProtocol.SocketIo) with { Url = "https://example.test", SocketIo = options ?? SocketIoOptions.Default },
            new RequestSender(new FakeHttpTransport((_, _) => throw new NotSupportedException())),
            _scopes,
            protocols: new ProtocolSessionFactory(services, new FakeDialogService()));
        return (editor, Assert.IsType<SocketIoSessionViewModel>(editor.Session));
    }

    private string[] Sent => [.. _ws.Connection.Sent.Select(f => Encoding.UTF8.GetString(f.Data))];

    private void Push(string text) => _ws.Connection.Push(new RealtimeFrame(false, Encoding.UTF8.GetBytes(text)));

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

    private async Task ConnectAsync(SocketIoSessionViewModel session, string ns = "/")
    {
        Push(Open);
        Push(ns == "/" ? "40{\"sid\":\"s\"}" : $"40{ns},{{\"sid\":\"s\"}}");
        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.True(session.IsConnected);
    }

    [Fact]
    public async Task Connect_resolves_variables_and_sends_the_namespace_and_auth_packet()
    {
        var (_, session) = Create(SocketIoOptions.Default with { Namespace = "/admin", Auth = "{\"token\":\"{{tok}}\"}" });

        await ConnectAsync(session, "/admin");

        Assert.Equal(["40/admin,{\"token\":\"t1\"}"], Sent);
        Assert.Equal("Disconnect", session.PrimaryText);
        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.False(session.IsActive);
    }

    [Fact]
    public async Task Emit_resolves_variables_and_requests_an_ack_when_asked()
    {
        var (_, session) = Create();
        await ConnectAsync(session);
        session.Event = "{{ev}}";
        session.Args = "[\"hi\",1]";

        await session.EmitCommand.ExecuteAsync(null);
        session.Ack = true;
        await session.EmitCommand.ExecuteAsync(null);

        Assert.Equal("", session.ComposerError);
        Assert.Equal(["42[\"chat\",\"hi\",1]", "421[\"chat\",\"hi\",1]"], Sent[1..]);
        Push("431[\"ok\"]");
        await WaitAsync(() => session.Log.Rows.Any(r => r.Message.Direction == MessageDirection.Received));
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Invalid_args_set_the_composer_error_until_the_next_edit()
    {
        var (_, session) = Create();
        await ConnectAsync(session);
        session.Event = "e";
        session.Args = "{nope";

        await session.EmitCommand.ExecuteAsync(null);

        Assert.NotEqual("", session.ComposerError);
        Assert.Single(Sent);
        session.Args = "{}";
        Assert.Equal("", session.ComposerError);
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Emit_needs_a_connection_and_an_event_name()
    {
        var (_, session) = Create();
        session.Event = "e";
        Assert.False(session.EmitCommand.CanExecute(null));

        await ConnectAsync(session);
        Assert.True(session.EmitCommand.CanExecute(null));

        session.Event = "  ";
        Assert.False(session.EmitCommand.CanExecute(null));
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Options_round_trip_and_raise_changed()
    {
        var options = new SocketIoOptions("/io/", "/n", "{}", "e", "[1]", true);
        var (editor, session) = Create(options);
        var changed = 0;
        session.Changed += (_, _) => changed++;

        Assert.Equal(options, editor.ToDefinition().SocketIo);
        session.Event = "f";

        Assert.Equal(options with { Event = "f" }, editor.ToDefinition().SocketIo);
        Assert.Equal(1, changed);
        await editor.DisposeAsync();
    }

    [Fact]
    public async Task Received_events_appear_in_the_log()
    {
        var (_, session) = Create();
        await ConnectAsync(session);

        Push("42[\"hello\",\"w\"]");

        await WaitAsync(() => session.Log.Rows.Any(r => r.Message.Direction == MessageDirection.Received));
        await session.PrimaryCommand.ExecuteAsync(null);
    }
}
