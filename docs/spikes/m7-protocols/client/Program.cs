using System.Text;
#if GRPC
using Grpc.Core;
using Grpc.Net.Client;
#endif
#if MQTT
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
#endif

// Spike M7-02: AOT client for Grpc.Net.Client and MQTTnet against the JIT test server.
var failures = 0;
void Check(string step, bool ok, string detail = "")
{
    Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {step} {detail}");
    if (!ok) failures++;
}

#if GRPC
try
{
    using var channel = GrpcChannel.ForAddress("http://127.0.0.1:5000", new GrpcChannelOptions { HttpHandler = new SocketsHttpHandler() });
    var invoker = channel.CreateCallInvoker();
    var raw = Marshallers.Create<byte[]>(b => b, b => b);
    var request = new byte[] { 0x0a, 0x03, (byte)'a', (byte)'b', (byte)'c' }; // HelloRequest { name = "abc" }

    var unary = new Method<byte[], byte[]>(MethodType.Unary, "greet.Greeter", "SayHello", raw, raw);
    var reply = await invoker.AsyncUnaryCall(unary, null, new CallOptions(), request);
    Check("grpc unary", Encoding.UTF8.GetString(reply).Contains("Hello abc"));

    var stream = new Method<byte[], byte[]>(MethodType.ServerStreaming, "greet.Greeter", "SayHelloStream", raw, raw);
    using var call = invoker.AsyncServerStreamingCall(stream, null, new CallOptions(), request);
    var count = 0;
    while (await call.ResponseStream.MoveNext(CancellationToken.None)) count++;
    Check("grpc server streaming", count == 3, $"messages={count}");

    var reflection = new Method<byte[], byte[]>(MethodType.DuplexStreaming, "grpc.reflection.v1.ServerReflection", "ServerReflectionInfo", raw, raw);
    using var bidi = invoker.AsyncDuplexStreamingCall(reflection, null, new CallOptions());
    await bidi.RequestStream.WriteAsync([0x3a, 0x00]); // list_services = ""
    await bidi.RequestStream.CompleteAsync();
    var listed = false;
    while (await bidi.ResponseStream.MoveNext(CancellationToken.None))
        listed |= Encoding.UTF8.GetString(bidi.ResponseStream.Current).Contains("greet.Greeter");
    Check("grpc reflection list_services", listed);
}
catch (Exception ex) { Check("grpc", false, ex.ToString()); }
#endif

#if MQTT
foreach (var version in new[] { MqttProtocolVersion.V311, MqttProtocolVersion.V500 })
{
    try
    {
        var client = new MqttClientFactory().CreateMqttClient();
        var received = new List<(string Topic, MqttQualityOfServiceLevel Qos)>();
        client.ApplicationMessageReceivedAsync += e =>
        {
            lock (received) received.Add((e.ApplicationMessage.Topic, e.ApplicationMessage.QualityOfServiceLevel));
            return Task.CompletedTask;
        };
        await client.ConnectAsync(new MqttClientOptionsBuilder().WithTcpServer("127.0.0.1", 1883).WithProtocolVersion(version).Build());
        await client.SubscribeAsync(new MqttClientSubscribeOptionsBuilder().WithTopicFilter("spike/#", MqttQualityOfServiceLevel.AtLeastOnce).Build());
        await client.PublishAsync(new MqttApplicationMessageBuilder().WithTopic("spike/q0").WithPayload("a"u8.ToArray()).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce).Build());
        await client.PublishAsync(new MqttApplicationMessageBuilder().WithTopic("spike/q1").WithPayload("b"u8.ToArray()).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce).Build());
        for (var i = 0; i < 50 && received.Count < 2; i++) await Task.Delay(100);
        Check($"mqtt {version}", received.Count == 2, $"received={received.Count}");
        await client.DisconnectAsync();
    }
    catch (Exception ex) { Check($"mqtt {version}", false, ex.ToString()); }
}
#endif


Check("end", true);
Console.WriteLine($"Mode done, failures={failures}");
return failures;
