using System.Collections.Concurrent;
using System.Net;
using System.Text;
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Server;
using Yaapic.Core.Realtime;
using Yaapic.Localization;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Shell;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>
/// MQTT requests end to end: shell view model, the real MQTTnet connector and session, real files, and an in-process MQTTnet broker on a
/// free loopback port that checks the credentials. The credentials come from a plain environment variable (the vault fixture is not used).
/// Everything waits on conditions with a timeout, never on a fixed delay.
/// </summary>
public sealed class Milestone7MqttEndToEndTests : IAsyncDisposable
{
    private const string Password = "s3cret";
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(10);

    private readonly int _port = TestPorts.Next();
    private readonly MqttServer _broker;
    private readonly ConcurrentQueue<string> _unsubscribed = new();
    private readonly ScriptedShellFixture _fx = new();
    private bool _stopped;

    public Milestone7MqttEndToEndTests()
    {
        _broker = new MqttServerFactory().CreateMqttServer(
            new MqttServerOptionsBuilder().WithDefaultEndpoint().WithDefaultEndpointPort(_port).WithDefaultEndpointBoundIPAddress(IPAddress.Loopback).Build());
        _broker.ValidatingConnectionAsync += e =>
        {
            if (e.UserName != "alice" || e.Password != Password)
            {
                e.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
            }

            return Task.CompletedTask;
        };
        _broker.ClientUnsubscribedTopicAsync += e =>
        {
            _unsubscribed.Enqueue(e.TopicFilter);
            return Task.CompletedTask;
        };
    }

    public async ValueTask DisposeAsync()
    {
        if (!_stopped)
        {
            await _broker.StopAsync();
        }

        _broker.Dispose();
        _fx.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(Budget);
        while (!Safe(condition))
        {
            try
            {
                await Task.Delay(20, timeout.Token);
            }
            catch (OperationCanceledException) when (!Ct.IsCancellationRequested)
            {
                Assert.Fail("Timed out waiting for: " + what);
            }
        }
    }

    // The log is mutated by the session threads; a torn read is retried by the next poll.
    private static bool Safe(Func<bool> condition)
    {
        try
        {
            return condition();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    private static MessageRowViewModel[] Rows(ProtocolSessionViewModel session)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                return [.. session.Log.Rows.Where(r => r is not null)]; // a torn read can yield null slots
            }
            catch (Exception ex) when (i < 20 && ex is InvalidOperationException or ArgumentException)
            {
                // Concurrent change, read again.
            }
        }
    }

    private static MessageRowViewModel[] Received(ProtocolSessionViewModel session, string topic) =>
        [.. Rows(session).Where(r => r.Direction == MessageDirection.Received && r.Label == topic)];

    private static bool HasSystem(ProtocolSessionViewModel session, string text) =>
        Rows(session).Any(r => r.Direction == MessageDirection.System && (r.Message.Text?.Contains(text, StringComparison.Ordinal) ?? false));

    private static string Detail(MessageRowViewModel row, string key) => row.Message.Details.Single(d => d.Key == key).Value;

    private static Task WaitConnectedAsync(ProtocolSessionViewModel session) =>
        WaitUntilAsync(() => session.IsActive && session.StateText == Strings.SessionConnected, "connected");

    private async Task<(ShellViewModel Shell, RequestEditorViewModel Tab, MqttSessionViewModel Session)> NewAsync(string version, string password = Password)
    {
        _fx.WriteFolder("live", "Live");
        _fx.WriteEnvironment("Dev", ("mqttUser", "alice"), ("mqttPassword", password));
        var shell = await _fx.NewShellAsync();
        shell.Environments.ActiveEnvironment = shell.Environments.Environments.Single(e => e.Name == "Dev");
        _fx.Dialogs.PromptAnswers.Enqueue("Broker");
        var folder = shell.Collections.Roots.First(r => r.IsFolder);
        await shell.Collections.NewRequestOfKindCommand.ExecuteAsync(new NewRequestArgs(folder, NewRequestChoice.Mqtt));
        var tab = shell.Tabs.ActiveTab!;
        tab.Url = $"mqtt://127.0.0.1:{_port}";
        var session = Assert.IsType<MqttSessionViewModel>(tab.Session);
        session.Username = "{{mqttUser}}";
        session.Password = "{{mqttPassword}}";
        session.Version = version;
        return (shell, tab, session);
    }

    private static void AddSubscription(MqttSessionViewModel session, string topic, int qos, bool enabled)
    {
        session.AddSubscriptionCommand.Execute(null);
        var row = session.Subscriptions[^1];
        row.Topic = topic;
        row.Qos = qos;
        row.Enabled = enabled;
    }

    private static async Task PublishAsync(MqttSessionViewModel session, string topic, string payload, int qos)
    {
        session.Topic = topic;
        session.Payload = payload;
        session.Qos = qos;
        await session.PublishCommand.ExecuteAsync(null);
        Assert.Equal("", session.ComposerError);
    }

    [Theory]
    [InlineData("3.1.1")]
    [InlineData("5.0")]
    public async Task SubscriptionsDeliverPublishesAndFollowTheEnabledFlag(string version)
    {
        await _broker.StartAsync();
        var (shell, tab, session) = await NewAsync(version);
        AddSubscription(session, "a/#", 0, true);
        AddSubscription(session, "b/+", 1, false);
        Assert.True(await shell.Tabs.SaveAsync(tab));

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitConnectedAsync(session);

        await PublishAsync(session, "a/1", "first", 0);
        await WaitUntilAsync(() => Received(session, "a/1").Length == 1, "the message on a/1");
        var a = Received(session, "a/1").Single();
        Assert.Equal("first", a.Message.Text);
        Assert.Equal("0", Detail(a, "qos"));
        Assert.Equal("false", Detail(a, "retain"));

        // b/+ is disabled: nothing arrives; a later message on a/2 (same publisher, same order) proves it was not just late.
        await PublishAsync(session, "b/x", "ignored", 1);
        await PublishAsync(session, "a/2", "marker", 0);
        await WaitUntilAsync(() => Received(session, "a/2").Length == 1, "the marker");
        Assert.Empty(Received(session, "b/x"));

        session.Subscriptions[1].Enabled = true;
        await WaitUntilAsync(() => HasSystem(session, Strings.MqttSubscribed("b/+", 1)), "the b/+ subscription");
        await PublishAsync(session, "b/x", "second", 1);
        await WaitUntilAsync(() => Received(session, "b/x").Length == 1, "the message on b/x");
        var b = Received(session, "b/x").Single();
        Assert.Equal("second", b.Message.Text);
        Assert.Equal("1", Detail(b, "qos"));

        session.Subscriptions[1].Enabled = false;
        await WaitUntilAsync(() => _unsubscribed.Contains("b/+"), "the broker dropping b/+");
        await PublishAsync(session, "b/x", "third", 1);
        await PublishAsync(session, "a/3", "marker", 0);
        await WaitUntilAsync(() => Received(session, "a/3").Length == 1, "the second marker");
        Assert.Single(Received(session, "b/x"));

        var file = await File.ReadAllTextAsync(Directory.GetFiles(_fx.PathOf("requests"), "*.request.yaml", SearchOption.AllDirectories).Single(), Ct);
        Assert.Contains("protocol: mqtt", file, StringComparison.Ordinal);
        Assert.Contains("mqtt:", file, StringComparison.Ordinal);
        Assert.Contains("a/#", file, StringComparison.Ordinal);
        Assert.Contains("b/+", file, StringComparison.Ordinal);
        Assert.Contains("{{mqttUser}}", file, StringComparison.Ordinal);

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => !session.IsActive, "disconnected");
    }

    [Fact]
    public async Task ARetainedMessagePublishedBeforeConnectingArrivesWithTheRetainFlag()
    {
        await _broker.StartAsync();
        using (var other = new MqttClientFactory().CreateMqttClient())
        {
            await other.ConnectAsync(
                new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", _port).WithCredentials("alice", Password).Build(), Ct);
            await other.PublishAsync(
                new MqttApplicationMessageBuilder().WithTopic("r/1").WithPayload(Encoding.UTF8.GetBytes("kept")).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).WithRetainFlag().Build(), Ct);
            await other.DisconnectAsync(cancellationToken: Ct);
        }

        var (_, _, session) = await NewAsync("5.0");
        AddSubscription(session, "r/#", 1, true);
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitConnectedAsync(session);

        await WaitUntilAsync(() => Received(session, "r/1").Length == 1, "the retained message");
        var row = Received(session, "r/1").Single();
        Assert.Equal("kept", row.Message.Text);
        Assert.Equal("true", Detail(row, "retain"));

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => !session.IsActive, "disconnected");
    }

    [Fact]
    public async Task AWrongPasswordShowsTheRefusal()
    {
        await _broker.StartAsync();
        var (_, _, session) = await NewAsync("3.1.1", "wrong");

        await session.PrimaryCommand.ExecuteAsync(null);

        await WaitUntilAsync(() => HasSystem(session, "refused"), "the refusal");
        Assert.False(session.IsActive);
    }

    [Fact]
    public async Task StoppingTheBrokerShowsConnectionLost()
    {
        await _broker.StartAsync();
        var (_, _, session) = await NewAsync("3.1.1");
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitConnectedAsync(session);

        await _broker.StopAsync();
        _stopped = true;

        var lost = Strings.RealtimeConnectionLost("").Split(':')[0].Trim();
        await WaitUntilAsync(() => HasSystem(session, lost) && !session.IsActive, "the connection lost message");
    }
}
