using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Storage;

namespace Yaapic.Infrastructure.Tests.Storage;

public sealed class RequestYamlProtocolTests
{
    private const string Header = "version: 1\nid: 6f1c2a3b-4d5e-4f60-8172-93a4b5c6d7e8\n";

    private static HttpRequestDefinition Create(RequestProtocol protocol) => HttpRequestDefinition.Create("r", protocol);

    public static TheoryData<HttpRequestDefinition> NonDefault() =>
    [
        Create(RequestProtocol.Sse),
        Create(RequestProtocol.WebSocket) with { WebSocket = new("chat, json", "{\n  \"a\": 1\n}", MessageFormat.Json) },
        Create(RequestProtocol.SocketIo) with { SocketIo = new("/io/", "/admin", "{\"t\":1}", "chat", "[1,\n2]", true) },
        Create(RequestProtocol.Mqtt) with
        {
            Mqtt = new("cid", "u", "{{pw}}", MqttVersion.V500, 30, false, [new("sensors/#", 2, true), new("a/b", 0, false)], "t/x", "line1\nline2", MessageFormat.Base64, 1, true),
        },
        Create(RequestProtocol.Grpc) with
        {
            Grpc = new(GrpcSchemaSource.Files, ["protos/a.proto"], ["protos", "lib"], "greet.Greeter/SayHello", "{\n  \"name\": \"x\"\n}"),
        },
    ];

    [Theory]
    [MemberData(nameof(NonDefault))]
    public void RoundTripKeepsEveryProtocol(HttpRequestDefinition request)
    {
        var back = RequestYamlSerializer.Deserialize(RequestYamlSerializer.Serialize(request));
        Assert.True(request.Normalized().IsEquivalentTo(back));
    }

    [Theory]
    [InlineData(RequestProtocol.WebSocket)]
    [InlineData(RequestProtocol.SocketIo)]
    [InlineData(RequestProtocol.Mqtt)]
    [InlineData(RequestProtocol.Grpc)]
    public void DefaultOptionsRoundTrip(RequestProtocol protocol)
    {
        var request = Create(protocol);
        var back = RequestYamlSerializer.Deserialize(RequestYamlSerializer.Serialize(request));
        Assert.True(request.IsEquivalentTo(back));
    }

    [Fact]
    public void WebSocketDefaultsAreOmitted()
    {
        var yaml = RequestYamlSerializer.Serialize(Create(RequestProtocol.WebSocket) with { Id = Guid.Parse("6f1c2a3b-4d5e-4f60-8172-93a4b5c6d7e8") });
        Assert.Equal(
            "version: 1\nid: 6f1c2a3b-4d5e-4f60-8172-93a4b5c6d7e8\nname: r\nprotocol: websocket\nurl: \"\"\nparams: []\nheaders: []\n"
            + "auth:\n  type: none\n  username: \"\"\n  password: \"\"\n  token: \"\"\n  key: \"\"\n  value: \"\"\n  in: header\n"
            + "settings:\n  timeoutSeconds: 0\n"
            + "scripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: \"\"\n",
            yaml);
    }

    [Fact]
    public void HttpRequestWritesNoProtocolKeys()
    {
        var yaml = RequestYamlSerializer.Serialize(HttpRequestDefinition.Create("r"));
        foreach (var key in new[] { "protocol", "websocket", "socketio", "mqtt", "grpc", "null" })
        {
            Assert.DoesNotContain(key, yaml);
        }

        Assert.Contains("method: GET\n", yaml);
        Assert.Contains("body:\n", yaml);
    }

    [Fact]
    public void NonHttpWritesNoHttpOnlyKeys()
    {
        var yaml = RequestYamlSerializer.Serialize(Create(RequestProtocol.Grpc) with
        {
            Method = HttpMethodKind.Post,
            Body = new RequestBody(BodyKind.Raw, RawContentType.Text, "x", [], ""),
            Settings = new RequestSettings(false, 5, HttpVersionPreference.Http2),
        });
        Assert.DoesNotContain("method:", yaml);
        Assert.DoesNotContain("body:", yaml);
        Assert.DoesNotContain("followRedirects", yaml);
        Assert.DoesNotContain("httpVersion", yaml);
        Assert.Contains("timeoutSeconds: 5", yaml);
        var back = RequestYamlSerializer.Deserialize(yaml);
        Assert.Equal(HttpMethodKind.Get, back.Method);
        Assert.Equal(RequestBody.None, back.Body);
        Assert.Equal(new RequestSettings(true, 5, HttpVersionPreference.Default), back.Settings);
    }

    [Fact]
    public void OtherProtocolOptionsAreNotWritten()
    {
        var yaml = RequestYamlSerializer.Serialize(Create(RequestProtocol.WebSocket) with { Mqtt = MqttOptions.Default with { Topic = "t" } });
        Assert.DoesNotContain("mqtt", yaml);
        Assert.DoesNotContain("topic", yaml);
    }

    [Fact]
    public void UnknownProtocolLoadsAsHttp()
    {
        var back = RequestYamlSerializer.Deserialize(Header + "protocol: carrier-pigeon\nmethod: POST\nwebsocket:\n  message: hi\n");
        Assert.Equal(RequestProtocol.Http, back.Protocol);
        Assert.Equal(HttpMethodKind.Post, back.Method);
        Assert.Null(back.WebSocket);
    }

    [Fact]
    public void MissingSectionGivesDefaults()
    {
        var back = RequestYamlSerializer.Deserialize(Header + "protocol: mqtt\n");
        Assert.Equal(MqttOptions.Default, back.Mqtt);
    }

    [Fact]
    public void OutOfRangeNumbersAreClamped()
    {
        var back = RequestYamlSerializer.Deserialize(
            Header + "protocol: mqtt\nmqtt:\n  keepAliveSeconds: 99999\n  qos: 7\n  subscriptions:\n    - topic: a\n      qos: -3\n      enabled: true\n");
        Assert.Equal(65535, back.Mqtt!.KeepAliveSeconds);
        Assert.Equal(2, back.Mqtt.Qos);
        Assert.Equal(0, back.Mqtt.Subscriptions[0].Qos);
    }

    [Fact]
    public void MultiLineTextsAreLiteralBlocks()
    {
        var yaml = RequestYamlSerializer.Serialize(Create(RequestProtocol.WebSocket) with { WebSocket = new("", "a\nb", MessageFormat.Text) });
        Assert.Contains("  message: |", yaml);
    }
}
