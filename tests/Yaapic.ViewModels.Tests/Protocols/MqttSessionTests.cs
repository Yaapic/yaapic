using System.Text;
using Yaapic.Core.Http;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Mqtt;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests.Protocols;

public sealed class MqttSessionTests
{
    private readonly FakeMqttConnector _mqtt = new();
    private readonly FakeVariableScopeProvider _scopes = new()
    {
        Scopes = new VariableScopes(new EnvironmentDefinition(Guid.NewGuid(), "dev", [new KeyValueEntry("dev", "d1"), new KeyValueEntry("pw", "secret")]), [], []),
    };

    private (RequestEditorViewModel Editor, MqttSessionViewModel Session) Create(MqttOptions? options = null, string url = "mqtt://broker.test")
    {
        var services = new ProtocolServices(
            new FakeWebSocketConnector(), new FakeSseConnector(), _mqtt, new FakeGrpcInvoker(), new InMemoryProtoSourceReader(),
            new FakeRequestAuthenticator(), TimeProvider.System, "");
        var editor = RequestEditorViewModel.FromDefinition(
            HttpRequestDefinition.Create("mq", RequestProtocol.Mqtt) with { Url = url, Mqtt = options ?? MqttOptions.Default },
            new RequestSender(new FakeHttpTransport((_, _) => throw new NotSupportedException())),
            _scopes,
            protocols: new ProtocolSessionFactory(services, new FakeDialogService()));
        return (editor, Assert.IsType<MqttSessionViewModel>(editor.Session));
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
    public async Task Connect_sends_the_resolved_request_and_subscribes_the_enabled_topics()
    {
        var (_, session) = Create(MqttOptions.Default with
        {
            ClientId = "c-{{dev}}",
            Username = "u",
            Password = "{{pw}}",
            Version = MqttVersion.V500,
            KeepAliveSeconds = 30,
            CleanSession = false,
            Subscriptions = [new("a/{{dev}}", 1, true), new("off", 0, false), new("b", 2, true)],
        });

        await session.PrimaryCommand.ExecuteAsync(null);

        var request = Assert.Single(_mqtt.Requests);
        Assert.Equal(("broker.test", 1883, "c-d1", "u", "secret", MqttVersion.V500, 30, false), (request.Host, request.Port, request.ClientId, request.Username, request.Password, request.Version, request.KeepAliveSeconds, request.CleanSession));
        Assert.Equal([("a/d1", 1), ("b", 2)], _mqtt.Connection.Subscribed);
        Assert.True(session.IsConnected);
        Assert.Equal("Disconnect", session.PrimaryText);
        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.False(session.IsActive);
    }

    [Fact]
    public async Task Invalid_url_is_logged_and_nothing_connects()
    {
        var (_, session) = Create(url: "ftp://nope");

        await session.PrimaryCommand.ExecuteAsync(null);

        Assert.Empty(_mqtt.Requests);
        Assert.False(session.IsActive);
        Assert.Contains(session.Log.Rows, r => r.Message.Text!.StartsWith("Could not connect", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Add_toggle_and_remove_while_connected_update_the_broker()
    {
        var (_, session) = Create();
        await session.PrimaryCommand.ExecuteAsync(null);

        session.AddSubscriptionCommand.Execute(null);
        var row = Assert.Single(session.Subscriptions);
        Assert.True(row.Enabled);
        Assert.Equal(0, row.Qos);
        row.Topic = "t/1";
        await session.CommitSubscriptionCommand.ExecuteAsync(row);
        Assert.Equal([("t/1", 0)], _mqtt.Connection.Subscribed);

        row.Enabled = false;
        Assert.Equal(["t/1"], _mqtt.Connection.Unsubscribed);
        row.Enabled = true;
        Assert.Equal(2, _mqtt.Connection.Subscribed.Count);

        await session.RemoveSubscriptionCommand.ExecuteAsync(row);
        Assert.Empty(session.Subscriptions);
        Assert.Equal(["t/1", "t/1"], _mqtt.Connection.Unsubscribed);
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Changing_the_topic_unsubscribes_the_old_one_and_subscribes_the_new_one()
    {
        var (_, session) = Create(MqttOptions.Default with { Subscriptions = [new("old", 0, true)] });
        await session.PrimaryCommand.ExecuteAsync(null);
        var row = session.Subscriptions[0];

        row.Topic = "new";
        await session.CommitSubscriptionCommand.ExecuteAsync(row);
        await session.CommitSubscriptionCommand.ExecuteAsync(row);

        Assert.Equal(["old"], _mqtt.Connection.Unsubscribed);
        Assert.Equal([("old", 0), ("new", 0)], _mqtt.Connection.Subscribed);
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Publish_needs_a_connection_and_resolves_variables()
    {
        var (_, session) = Create();
        session.Topic = "x/{{dev}}";
        session.Payload = "p-{{dev}}";
        session.Qos = 1;
        session.Retain = true;
        Assert.False(session.PublishCommand.CanExecute(null));

        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.True(session.PublishCommand.CanExecute(null));
        await session.PublishCommand.ExecuteAsync(null);

        Assert.Equal("", session.ComposerError);
        var published = Assert.Single(_mqtt.Connection.Published);
        Assert.Equal(("x/d1", "p-d1", 1, true), (published.Topic, Encoding.UTF8.GetString(published.Payload), published.Qos, published.Retain));
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Publish_to_a_wildcard_topic_sets_the_composer_error_until_the_next_edit()
    {
        var (_, session) = Create();
        await session.PrimaryCommand.ExecuteAsync(null);
        session.Topic = "a/#";

        await session.PublishCommand.ExecuteAsync(null);

        Assert.NotEqual("", session.ComposerError);
        Assert.Empty(_mqtt.Connection.Published);
        session.Topic = "a/b";
        Assert.Equal("", session.ComposerError);
        await session.PrimaryCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Options_round_trip_and_raise_changed()
    {
        var options = new MqttOptions("c", "u", "p", MqttVersion.V500, 10, false, [new("s", 2, false)], "t", "pl", MessageFormat.Json, 1, true);
        var (editor, session) = Create(options);
        var changed = 0;
        session.Changed += (_, _) => changed++;

        Assert.Equal(options.Subscriptions, editor.ToDefinition().Mqtt!.Subscriptions);
        Assert.Equal(options with { Subscriptions = editor.ToDefinition().Mqtt!.Subscriptions }, editor.ToDefinition().Mqtt);
        session.Username = "v";
        session.Subscriptions[0].Topic = "s2";

        Assert.Equal("v", editor.ToDefinition().Mqtt!.Username);
        Assert.Equal("s2", editor.ToDefinition().Mqtt!.Subscriptions[0].Topic);
        Assert.Equal(2, changed);
        await editor.DisposeAsync();
    }

    [Fact]
    public async Task Incoming_messages_appear_in_the_log()
    {
        var (_, session) = Create();
        await session.PrimaryCommand.ExecuteAsync(null);

        _mqtt.Connection.Push(new MqttIncoming("t", "hi"u8.ToArray(), 0, false));

        await WaitAsync(() => session.Log.Rows.Any(r => r.Message.Direction == MessageDirection.Received));
        await session.PrimaryCommand.ExecuteAsync(null);
    }
}
