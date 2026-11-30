using Yaapic.Domain.Http;

namespace Yaapic.Domain.Tests;

public class ProtocolOptionsTests
{
    [Fact]
    public void Defaults_match_the_adrs()
    {
        Assert.Equal(new WebSocketOptions("", "", MessageFormat.Text), WebSocketOptions.Default);
        Assert.Equal(new SocketIoOptions("/socket.io/", "/", "", "", "", false), SocketIoOptions.Default);
        Assert.Equal(60, MqttOptions.Default.KeepAliveSeconds);
        Assert.True(MqttOptions.Default.CleanSession);
        Assert.Equal(MqttVersion.V311, MqttOptions.Default.Version);
        Assert.Equal(GrpcSchemaSource.Reflection, GrpcOptions.Default.Source);
    }

    [Theory]
    [InlineData(RequestProtocol.Http)]
    [InlineData(RequestProtocol.WebSocket)]
    [InlineData(RequestProtocol.Sse)]
    [InlineData(RequestProtocol.SocketIo)]
    [InlineData(RequestProtocol.Mqtt)]
    [InlineData(RequestProtocol.Grpc)]
    public void Create_sets_protocol_and_only_its_options(RequestProtocol protocol)
    {
        var r = HttpRequestDefinition.Create("x", protocol);
        Assert.Equal(protocol, r.Protocol);
        Assert.Equal(protocol == RequestProtocol.WebSocket, r.WebSocket is not null);
        Assert.Equal(protocol == RequestProtocol.SocketIo, r.SocketIo is not null);
        Assert.Equal(protocol == RequestProtocol.Mqtt, r.Mqtt is not null);
        Assert.Equal(protocol == RequestProtocol.Grpc, r.Grpc is not null);
    }

    [Fact]
    public void Http_request_defaults_to_http_without_options()
    {
        var r = HttpRequestDefinition.Create("x");
        Assert.Equal(RequestProtocol.Http, r.Protocol);
        Assert.Null(r.Mqtt);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Qos_out_of_range_throws(int qos)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MqttSubscription("t", qos, true));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MqttOptions("", "", "", MqttVersion.V311, 60, true, [], "", "", MessageFormat.Text, qos, false));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public void Keep_alive_out_of_range_throws(int seconds) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MqttOptions("", "", "", MqttVersion.V311, seconds, true, [], "", "", MessageFormat.Text, 0, false));

    [Fact]
    public void Keep_alive_bounds_are_accepted()
    {
        _ = new MqttOptions("", "", "", MqttVersion.V311, 0, true, [], "", "", MessageFormat.Text, 2, false);
        _ = new MqttOptions("", "", "", MqttVersion.V311, 65535, true, [], "", "", MessageFormat.Text, 0, false);
    }

    private static HttpRequestDefinition Full() => HttpRequestDefinition.Create("x") with
    {
        Protocol = RequestProtocol.Mqtt,
        WebSocket = WebSocketOptions.Default,
        SocketIo = SocketIoOptions.Default,
        Mqtt = MqttOptions.Default with { Subscriptions = [new("a/#", 1, true)] },
        Grpc = GrpcOptions.Default with { ProtoFiles = ["a.proto"], ImportPaths = ["inc"] },
    };

    [Fact]
    public void IsEquivalentTo_ignores_list_instances()
    {
        var a = Full();
        var b = a with
        {
            Mqtt = a.Mqtt! with { Subscriptions = [new("a/#", 1, true)] },
            Grpc = a.Grpc! with { ProtoFiles = ["a.proto"], ImportPaths = ["inc"] },
        };
        Assert.True(a.IsEquivalentTo(b));
        Assert.Equal(a.Mqtt.GetHashCode(), b.Mqtt!.GetHashCode());
        Assert.Equal(a.Grpc.GetHashCode(), b.Grpc!.GetHashCode());
    }

    [Fact]
    public void IsEquivalentTo_detects_each_change()
    {
        var a = Full();
        Assert.False(a.IsEquivalentTo(a with { Protocol = RequestProtocol.Grpc }));
        Assert.False(a.IsEquivalentTo(a with { WebSocket = WebSocketOptions.Default with { Message = "m" } }));
        Assert.False(a.IsEquivalentTo(a with { SocketIo = SocketIoOptions.Default with { Ack = true } }));
        Assert.False(a.IsEquivalentTo(a with { Mqtt = a.Mqtt! with { Subscriptions = [new("a/#", 2, true)] } }));
        Assert.False(a.IsEquivalentTo(a with { Mqtt = a.Mqtt! with { Retain = true } }));
        Assert.False(a.IsEquivalentTo(a with { Grpc = a.Grpc! with { ImportPaths = [] } }));
        Assert.False(a.IsEquivalentTo(a with { Grpc = a.Grpc! with { Method = "m" } }));
    }

    [Fact]
    public void Normalized_drops_other_options_and_fills_missing()
    {
        var n = Full().Normalized();
        Assert.Null(n.WebSocket);
        Assert.Null(n.SocketIo);
        Assert.Null(n.Grpc);
        Assert.NotNull(n.Mqtt);

        var filled = (HttpRequestDefinition.Create("x") with { Protocol = RequestProtocol.SocketIo }).Normalized();
        Assert.Equal(SocketIoOptions.Default, filled.SocketIo);
    }

    [Fact]
    public void Extensions_describe_protocols()
    {
        Assert.Equal("", RequestProtocol.Http.Badge());
        Assert.Equal("WS", RequestProtocol.WebSocket.Badge());
        Assert.Equal("SSE", RequestProtocol.Sse.Badge());
        Assert.Equal("SIO", RequestProtocol.SocketIo.Badge());
        Assert.Equal("MQTT", RequestProtocol.Mqtt.Badge());
        Assert.Equal("gRPC", RequestProtocol.Grpc.Badge());
        Assert.Equal("Socket.IO", RequestProtocol.SocketIo.DisplayName());
        Assert.Equal("HTTP", RequestProtocol.Http.DisplayName());
        Assert.True(RequestProtocol.Mqtt.IsSessionBased());
        Assert.False(RequestProtocol.Grpc.IsSessionBased());
        Assert.False(RequestProtocol.Http.IsSessionBased());
    }
}
