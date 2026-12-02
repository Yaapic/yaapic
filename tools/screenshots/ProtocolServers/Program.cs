// Starts the local servers the milestone 7 screenshots talk to, then waits until the process is killed:
// 5201 HTTP (/graphql with introspection, /soap), 5202 realtime (/ws/echo, /sse, /socket.io/ with the /admin namespace),
// 5203 MQTT broker, 5204 gRPC (h2c, reflection), 5200 the "Bookstore API" of the wiki sample workspace (SampleApi.cs). The first two classes come from the end-to-end tests.
using System.Net;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MQTTnet.Server;
using Yaapic.Infrastructure.Tests;
using Yaapic.Infrastructure.Tests.EndToEnd;

using var http = new LoopbackServer();
using var realtime = new RealtimeLoopbackServer();
var broker = new MqttServerFactory().CreateMqttServer(
    new MqttServerOptionsBuilder().WithDefaultEndpoint().WithDefaultEndpointPort(5203).WithDefaultEndpointBoundIPAddress(IPAddress.Loopback).Build());
await broker.StartAsync();
var builder = WebApplication.CreateSlimBuilder();
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 5204, o => o.Protocols = HttpProtocols.Http2));
builder.Logging.ClearProviders();
builder.Services.AddGrpc();
builder.Services.AddGrpcReflection();
var grpc = builder.Build();
grpc.MapGrpcService<LabService>();
grpc.MapGrpcReflectionService();
await grpc.StartAsync();
await SampleApi.StartAsync();
Console.WriteLine("READY");
await Task.Delay(Timeout.Infinite);

namespace Yaapic.Infrastructure.Tests
{
    internal static class TestPorts
    {
        private static int _next = 5200;

        public static int Next() => Interlocked.Increment(ref _next);
    }

    internal sealed class LabService : Yaapic.Infrastructure.Tests.EndToEnd.Lab.Lab.LabBase
    {
        public override Task<Yaapic.Infrastructure.Tests.EndToEnd.Lab.Note> Echo(Yaapic.Infrastructure.Tests.EndToEnd.Lab.Note request, ServerCallContext context) => Task.FromResult(request);

        public override async Task Count(Yaapic.Infrastructure.Tests.EndToEnd.Lab.Number request, IServerStreamWriter<Yaapic.Infrastructure.Tests.EndToEnd.Lab.Number> responseStream, ServerCallContext context)
        {
            for (var i = 1; i <= request.Value; i++)
            {
                await responseStream.WriteAsync(new Yaapic.Infrastructure.Tests.EndToEnd.Lab.Number { Value = i });
                await Task.Delay(150);
            }
        }

        public override async Task Chat(IAsyncStreamReader<Yaapic.Infrastructure.Tests.EndToEnd.Lab.Note> requestStream, IServerStreamWriter<Yaapic.Infrastructure.Tests.EndToEnd.Lab.Note> responseStream, ServerCallContext context)
        {
            await foreach (var note in requestStream.ReadAllAsync())
            {
                await responseStream.WriteAsync(note);
            }
        }
    }
}
