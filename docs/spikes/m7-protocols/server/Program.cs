using Grpc.Core;
using MQTTnet.Server;
using Spike;

// Throwaway JIT test server: gRPC (h2c on 5000) with reflection, plus an MQTT broker on 127.0.0.1:1883.
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.ListenLocalhost(5000, l => l.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2));
builder.Services.AddGrpc();
builder.Services.AddGrpcReflection();
var app = builder.Build();
app.MapGrpcService<GreeterService>();
app.MapGrpcReflectionService();

var broker = new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder().WithDefaultEndpoint().WithDefaultEndpointBoundIPAddress(System.Net.IPAddress.Loopback).Build());
await broker.StartAsync();
Console.WriteLine("READY");
await app.RunAsync();

internal sealed class GreeterService : Greeter.GreeterBase
{
    public override Task<HelloReply> SayHello(HelloRequest request, ServerCallContext context) =>
        Task.FromResult(new HelloReply { Message = "Hello " + request.Name });

    public override async Task SayHelloStream(HelloRequest request, IServerStreamWriter<HelloReply> stream, ServerCallContext context)
    {
        for (var i = 1; i <= 3; i++) await stream.WriteAsync(new HelloReply { Message = $"Hello {request.Name} #{i}" });
    }
}
