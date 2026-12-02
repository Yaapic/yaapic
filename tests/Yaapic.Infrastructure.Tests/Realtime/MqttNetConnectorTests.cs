using System.Net;
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Server;
using Yaapic.Core.Certificates;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Mqtt;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Realtime;

namespace Yaapic.Infrastructure.Tests.Realtime;

public sealed class MqttNetConnectorTests : IAsyncDisposable
{
    private readonly int _port = TestPorts.Next();
    private readonly MqttServer _broker;
    private readonly MqttNetConnector _connector = new(new NoCertificates());
    private bool _stopped;

    public MqttNetConnectorTests()
    {
        _broker = new MqttServerFactory().CreateMqttServer(
            new MqttServerOptionsBuilder().WithDefaultEndpoint().WithDefaultEndpointPort(_port).WithDefaultEndpointBoundIPAddress(IPAddress.Loopback).Build());
        _broker.ValidatingConnectionAsync += e =>
        {
            if (e.UserName == "bad")
            {
                e.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
            }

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
    }

    [Theory]
    [InlineData(MqttVersion.V311)]
    [InlineData(MqttVersion.V500)]
    public async Task Connects_and_receives_its_own_publish_at_both_qos(MqttVersion version)
    {
        await _broker.StartAsync();
        await using var connection = await ConnectAsync(version);
        var received = new List<MqttIncoming>();
        connection.MessageReceived += (_, m) =>
        {
            lock (received)
            {
                received.Add(m);
            }
        };

        Assert.Equal(1, await connection.SubscribeAsync("t/#", 1, TestContext.Current.CancellationToken));
        await connection.PublishAsync("t/a", [1, 2], 0, false, TestContext.Current.CancellationToken);
        await connection.PublishAsync("t/b", [3], 1, false, TestContext.Current.CancellationToken);
        await WaitAsync(() => Count(received) == 2);

        lock (received)
        {
            var a = received.Single(m => m.Topic == "t/a");
            var b = received.Single(m => m.Topic == "t/b");
            Assert.Equal([1, 2], a.Payload);
            Assert.Equal([3], b.Payload);
            Assert.Equal(1, b.Qos);
        }
    }

    [Fact]
    public async Task Credentials_are_accepted_or_refused_by_the_broker()
    {
        await _broker.StartAsync();
        await using (await ConnectAsync(MqttVersion.V311, "good", "pw"))
        {
        }

        var e = await Assert.ThrowsAsync<RealtimeConnectException>(() => ConnectAsync(MqttVersion.V311, "bad", "pw"));
        Assert.Contains("refused", e.Message);
    }

    [Fact]
    public async Task A_retained_message_is_delivered_on_subscribe_and_unsubscribe_stops_delivery()
    {
        await _broker.StartAsync();
        await using var connection = await ConnectAsync(MqttVersion.V500);
        await connection.PublishAsync("r/x", [9], 1, true, TestContext.Current.CancellationToken);
        var received = new List<MqttIncoming>();
        connection.MessageReceived += (_, m) =>
        {
            lock (received)
            {
                received.Add(m);
            }
        };

        await connection.SubscribeAsync("r/x", 0, TestContext.Current.CancellationToken);
        await WaitAsync(() => Count(received) == 1);
        Assert.True(received[0].Retain);

        await connection.UnsubscribeAsync("r/x", TestContext.Current.CancellationToken);
        await connection.PublishAsync("r/x", [8], 1, false, TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(1, Count(received));
    }

    [Fact]
    public async Task Stopping_the_broker_raises_Disconnected_but_a_local_disconnect_does_not()
    {
        await _broker.StartAsync();
        await using (var local = await ConnectAsync(MqttVersion.V311))
        {
            var raised = false;
            local.Disconnected += (_, _) => raised = true;
            await local.DisconnectAsync(TestContext.Current.CancellationToken);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            Assert.False(raised);
        }

        await using var connection = await ConnectAsync(MqttVersion.V311);
        var reason = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Disconnected += (_, r) => reason.TrySetResult(r);
        await _broker.StopAsync();
        _stopped = true;

        Assert.False(string.IsNullOrEmpty(await reason.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Connecting_to_a_closed_port_fails()
    {
        await Assert.ThrowsAsync<RealtimeConnectException>(() => ConnectAsync(MqttVersion.V311));
    }

    private static int Count(List<MqttIncoming> list)
    {
        lock (list)
        {
            return list.Count;
        }
    }

    private Task<IMqttConnection> ConnectAsync(MqttVersion version, string? user = null, string? password = null) =>
        _connector.ConnectAsync(
            new MqttConnectRequest(
                "127.0.0.1", _port, false, "test-" + Guid.NewGuid().ToString("N")[..8], user, password, version, 30, true,
                TimeSpan.FromSeconds(5), new Uri($"mqtt://127.0.0.1:{_port}")),
            TestContext.Current.CancellationToken);

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    private sealed class NoCertificates : IClientCertificateProvider
    {
        public Task<ClientCertificateLookup> FindAsync(Uri url, CancellationToken ct) =>
            Task.FromResult(new ClientCertificateLookup(null, null, null));
    }
}
