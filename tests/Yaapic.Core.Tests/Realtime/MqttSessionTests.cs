using System.Text;
using System.Text.RegularExpressions;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Mqtt;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Realtime;

public class MqttSessionTests
{
    private static readonly MqttConnectRequest Request = new(
        "broker.test", 1883, false, "cid", null, null, MqttVersion.V311, 60, true, TimeSpan.FromSeconds(5), new("mqtt://broker.test:1883"));

    private readonly FakeMqttConnector _connector = new();
    private readonly ManualTimeProvider _time = new(DateTimeOffset.UnixEpoch);
    private readonly MessageLog _log;
    private readonly MqttSession _session;

    public MqttSessionTests()
    {
        _log = new MessageLog(_time);
        _session = new MqttSession(_connector, _log, _time);
    }

    private string[] Lines => [.. _log.Snapshot().Select(m => m.Text ?? "<bin>")];

    private static (MqttConnectRequest? Request, string? Error, IReadOnlyList<string> Unresolved) Resolve(
        string url, MqttOptions? options = null, params (string K, string V)[] vars)
    {
        var source = new EnvironmentVariableSource(
            EnvironmentDefinition.Create("e") with { Variables = [.. vars.Select(v => new KeyValueEntry(v.K, v.V))] });
        return MqttTarget.Resolve(HttpRequestDefinition.Create("r", RequestProtocol.Mqtt) with { Url = url, Mqtt = options }, source);
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    [Theory]
    [InlineData("broker.test", "broker.test", 1883, false)]
    [InlineData("mqtt://broker.test", "broker.test", 1883, false)]
    [InlineData("tcp://broker.test:1999", "broker.test", 1999, false)]
    [InlineData("mqtts://broker.test", "broker.test", 8883, true)]
    [InlineData("ssl://broker.test:9000", "broker.test", 9000, true)]
    public void Resolve_reads_every_scheme_and_default_port(string url, string host, int port, bool tls)
    {
        var (request, error, _) = Resolve(url);

        Assert.Null(error);
        Assert.Equal((host, port, tls), (request!.Host, request.Port, request.UseTls));
        Assert.Equal(TimeSpan.FromSeconds(30), request.ConnectTimeout);
    }

    [Fact]
    public void Resolve_substitutes_variables_and_nulls_empty_credentials()
    {
        var options = MqttOptions.Default with { ClientId = "{{id}}", Username = "{{user}}", Password = "", KeepAliveSeconds = 15, CleanSession = false };
        var (request, _, unresolved) = Resolve("{{host}}", options, ("id", "c1"), ("user", "bob"), ("host", "mqtts://h.test"));

        Assert.Equal(("h.test", "c1", "bob", null, 15, false), (request!.Host, request.ClientId, request.Username, request.Password, request.KeepAliveSeconds, request.CleanSession));
        Assert.Empty(unresolved);
        Assert.Equal("mqtts://h.test:8883/", request.DisplayUrl.ToString());
    }

    [Fact]
    public void Resolve_reports_unresolved_names_once()
    {
        var (_, _, unresolved) = Resolve("{{a}}.test", MqttOptions.Default with { Username = "{{a}}{{b}}" });

        Assert.Equal(["a", "b"], unresolved);
    }

    [Fact]
    public void Resolve_generates_a_client_id_when_blank()
    {
        var (first, _, _) = Resolve("broker.test");
        var (second, _, _) = Resolve("broker.test");

        Assert.Matches(new Regex("^yaapic-[0-9a-f]{8}$"), first!.ClientId);
        Assert.NotEqual(first.ClientId, second!.ClientId);
    }

    [Theory]
    [InlineData("http://broker.test")]
    [InlineData("mqtt://")]
    [InlineData("")]
    public void Resolve_rejects_an_invalid_url(string url)
    {
        var (request, error, _) = Resolve(url);

        Assert.Null(request);
        Assert.Contains("is not a valid MQTT URL", error);
    }

    [Fact]
    public async Task Connect_logs_the_line_and_subscribes_enabled_subscriptions_only()
    {
        await _session.ConnectAsync(Request, [new("a/#", 1, true), new("off", 0, false), new("b", 2, true)], ["x"], CancellationToken.None);

        Assert.Equal(SessionState.Connected, _session.State);
        Assert.Equal([("a/#", 1), ("b", 2)], _connector.Connection.Subscribed);
        Assert.Equal(
            [
                "Unresolved variables: x",
                "Connected to mqtt://broker.test:1883/ in 0 ms (client id cid)",
                "Subscribed to a/# (QoS 1)",
                "Subscribed to b (QoS 2)",
            ],
            Lines);
    }

    [Fact]
    public async Task A_refused_subscription_is_logged()
    {
        _connector.Connection.RefusedTopics.Add("no");
        await _session.ConnectAsync(Request, [new("no", 0, true)], [], CancellationToken.None);

        Assert.Equal("Subscription to no was refused", Lines[^1]);
    }

    [Fact]
    public async Task Connect_refusal_logs_the_reason_and_stays_disconnected()
    {
        _connector.ConnectError = new("Not authorized");
        await _session.ConnectAsync(Request, [], [], CancellationToken.None);

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(["Could not connect: Not authorized"], Lines);
    }

    [Fact]
    public async Task Toggling_a_subscription_while_connected_subscribes_or_unsubscribes()
    {
        await _session.SetSubscriptionAsync(new("t", 0, true), CancellationToken.None);
        Assert.Empty(_connector.Connection.Subscribed);

        await _session.ConnectAsync(Request, [], [], CancellationToken.None);
        await _session.SetSubscriptionAsync(new("t", 1, true), CancellationToken.None);
        await _session.SetSubscriptionAsync(new("t", 1, false), CancellationToken.None);

        Assert.Equal([("t", 1)], _connector.Connection.Subscribed);
        Assert.Equal(["t"], _connector.Connection.Unsubscribed);
    }

    [Fact]
    public async Task Incoming_text_and_binary_are_logged_with_details()
    {
        await _session.ConnectAsync(Request, [], [], CancellationToken.None);
        _connector.Connection.Push(new("a/b", Encoding.UTF8.GetBytes("hi"), 1, true));
        _connector.Connection.Push(new("c", [0xFF, 0x00], 0, false));

        var messages = _log.Snapshot().Skip(1).ToList();
        Assert.Equal((MessageDirection.Received, "a/b", "hi"), (messages[0].Direction, messages[0].Label, messages[0].Text));
        Assert.Equal([new("qos", "1"), new("retain", "true")], messages[0].Details);
        Assert.Equal(new byte[] { 0xFF, 0x00 }, messages[1].Binary);
        Assert.Equal([new("qos", "0"), new("retain", "false")], messages[1].Details);
    }

    [Fact]
    public async Task Publish_validates_the_topic_and_the_payload()
    {
        Assert.Equal("Not connected.", await _session.PublishAsync("t", "x", MessageFormat.Text, 0, false, CancellationToken.None));
        await _session.ConnectAsync(Request, [], [], CancellationToken.None);

        Assert.Equal("Enter a topic without wildcards.", await _session.PublishAsync(" ", "x", MessageFormat.Text, 0, false, CancellationToken.None));
        Assert.Equal("Enter a topic without wildcards.", await _session.PublishAsync("a/+", "x", MessageFormat.Text, 0, false, CancellationToken.None));
        Assert.Equal("Enter a topic without wildcards.", await _session.PublishAsync("a/#", "x", MessageFormat.Text, 0, false, CancellationToken.None));
        Assert.NotNull(await _session.PublishAsync("t", "{", MessageFormat.Json, 0, false, CancellationToken.None));
        Assert.Empty(_connector.Connection.Published);
    }

    [Fact]
    public async Task Publish_sends_and_logs_text_and_binary()
    {
        await _session.ConnectAsync(Request, [], [], CancellationToken.None);

        Assert.Null(await _session.PublishAsync("t", "hello", MessageFormat.Text, 2, true, CancellationToken.None));
        Assert.Null(await _session.PublishAsync("b", "AQI=", MessageFormat.Base64, 0, false, CancellationToken.None));

        Assert.Equal([("t", 2, true), ("b", 0, false)], _connector.Connection.Published.Select(p => (p.Topic, p.Qos, p.Retain)));
        Assert.Equal(new byte[] { 1, 2 }, _connector.Connection.Published[1].Payload);
        var sent = _log.Snapshot().Skip(1).ToList();
        Assert.Equal((MessageDirection.Sent, "t", "hello"), (sent[0].Direction, sent[0].Label, sent[0].Text));
        Assert.Equal([new("qos", "2"), new("retain", "true")], sent[0].Details);
        Assert.Equal(new byte[] { 1, 2 }, sent[1].Binary);
    }

    [Fact]
    public async Task Connection_lost_logs_and_disconnects()
    {
        await _session.ConnectAsync(Request, [], [], CancellationToken.None);
        _connector.Connection.Drop("network down");

        await WaitAsync(() => _session.State == SessionState.Disconnected);
        Assert.Equal("Connection lost: network down", Lines[^1]);
        Assert.Equal(1, _connector.Connection.Disposals);
    }

    [Fact]
    public async Task Disconnect_sends_disconnect_and_logs()
    {
        await _session.ConnectAsync(Request, [], [], CancellationToken.None);
        await _session.DisconnectAsync();

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(1, _connector.Connection.Disconnects);
        Assert.Equal(1, _connector.Connection.Disposals);
        Assert.Equal("Disconnected", Lines[^1]);
    }

    [Fact]
    public async Task Dispose_releases_the_connection_without_a_line()
    {
        await _session.ConnectAsync(Request, [], [], CancellationToken.None);
        await _session.DisposeAsync();
        _connector.Connection.Drop("late");

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(1, _connector.Connection.Disposals);
        Assert.Single(Lines);
    }
}
