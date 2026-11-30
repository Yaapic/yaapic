using System.Net;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Yaapic.Core.Certificates;
using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Infrastructure.Grpc;

namespace Yaapic.Infrastructure.Tests.Grpc;

public sealed class GrpcNetInvokerTests : IAsyncLifetime
{
    private readonly int _port = TestPorts.Next();
    private readonly GrpcNetInvoker _invoker = new(new NoCertificates());
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private WebApplication _server = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, _port, o => o.Protocols = HttpProtocols.Http2));
        builder.Logging.ClearProviders();
        builder.Services.AddGrpc();
        _server = builder.Build();
        _server.MapGrpcService<EchoService>();
        await _server.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task Unary_returns_the_message_then_ok()
    {
        await using var call = await StartAsync("Unary", MethodKind.Unary);
        await call.WriteAsync(Encode("hello"), Ct);
        Assert.Equal("hello", Decode(await call.ReadAsync(Ct)));
        Assert.Null(await call.ReadAsync(Ct));
        Assert.Equal(0, call.Status.Code);
    }

    [Fact]
    public async Task Server_streaming_returns_every_message()
    {
        await using var call = await StartAsync("ServerStream", MethodKind.ServerStreaming);
        await call.WriteAsync(Encode("x"), Ct);
        Assert.Equal("x0", Decode(await call.ReadAsync(Ct)));
        Assert.Equal("x1", Decode(await call.ReadAsync(Ct)));
        Assert.Equal("x2", Decode(await call.ReadAsync(Ct)));
        Assert.Null(await call.ReadAsync(Ct));
        Assert.Equal(0, call.Status.Code);
    }

    [Fact]
    public async Task Client_streaming_sends_many_and_gets_one()
    {
        await using var call = await StartAsync("ClientStream", MethodKind.ClientStreaming);
        await call.WriteAsync(Encode("a"), Ct);
        await call.WriteAsync(Encode("b"), Ct);
        await call.CompleteAsync();
        Assert.Equal("a,b", Decode(await call.ReadAsync(Ct)));
        Assert.Null(await call.ReadAsync(Ct));
        Assert.Equal(0, call.Status.Code);
    }

    [Fact]
    public async Task Bidi_echoes_each_message()
    {
        await using var call = await StartAsync("Bidi", MethodKind.Bidi);
        await call.WriteAsync(Encode("a"), Ct);
        Assert.Equal("a", Decode(await call.ReadAsync(Ct)));
        await call.WriteAsync(Encode("b"), Ct);
        Assert.Equal("b", Decode(await call.ReadAsync(Ct)));
        await call.CompleteAsync();
        Assert.Null(await call.ReadAsync(Ct));
        Assert.Equal(0, call.Status.Code);
    }

    [Fact]
    public async Task Metadata_text_and_binary_reach_the_server_and_headers_come_back()
    {
        List<GrpcMetadataEntry> metadata = [new("x-text", "abc", null), new("x-data-bin", null, [1, 2, 3])];
        await using var call = await StartAsync("Unary", MethodKind.Unary, metadata);
        await call.WriteAsync(Encode("m"), Ct);
        Assert.Equal("m|abc|1-2-3", Decode(await call.ReadAsync(Ct)));
        var headers = await call.ResponseHeadersAsync();
        Assert.Contains(headers, h => h.Key == "x-reply" && h.Value == "yes");
    }

    [Fact]
    public async Task Error_status_and_trailers_are_reported_without_throwing()
    {
        await using var call = await StartAsync("Fail", MethodKind.Unary);
        await call.WriteAsync(Encode("f"), Ct);
        Assert.Null(await call.ReadAsync(Ct));
        Assert.Equal(5, call.Status.Code);
        Assert.Equal("nope", call.Status.Detail);
        Assert.Contains(call.Trailers, t => t.Key == "x-trailer" && t.Value == "t1");
    }

    [Fact]
    public async Task Deadline_exceeded_is_reported()
    {
        await using var call = await StartAsync("Slow", MethodKind.Unary, deadline: TimeSpan.FromMilliseconds(200));
        await call.WriteAsync(Encode("s"), Ct);
        Assert.Null(await call.ReadAsync(Ct));
        Assert.Equal(4, call.Status.Code);
    }

    [Fact]
    public async Task Cancelling_the_token_ends_the_call_as_cancelled()
    {
        using var cts = new CancellationTokenSource();
        await using var call = await StartAsync("Slow", MethodKind.Unary, ct: cts.Token);
        await call.WriteAsync(Encode("s"), Ct);
        var read = call.ReadAsync(Ct);
        await cts.CancelAsync();
        Assert.Null(await read);
        Assert.Equal(1, call.Status.Code);
    }

    [Fact]
    public async Task Connection_refused_gives_unavailable()
    {
        var target = new GrpcCallTarget(new Uri($"http://127.0.0.1:{TestPorts.Next()}"), "echo.Echo", "Unary", MethodKind.Unary, [], null);
        await using var call = await _invoker.StartAsync(target, Ct);
        await call.WriteAsync(Encode("x"), Ct);
        Assert.Null(await call.ReadAsync(Ct));
        Assert.Equal(14, call.Status.Code);
        Assert.Empty(await call.ResponseHeadersAsync());
    }

    private static byte[] Encode(string text) => new Msg { Text = text }.ToByteArray();

    private static string? Decode(byte[]? bytes) => bytes is null ? null : Msg.Parser.ParseFrom(bytes).Text;

    private Task<IGrpcCall> StartAsync(
        string method, MethodKind kind, IReadOnlyList<GrpcMetadataEntry>? metadata = null, TimeSpan? deadline = null, CancellationToken? ct = null) =>
        _invoker.StartAsync(new(new Uri($"http://127.0.0.1:{_port}"), "echo.Echo", method, kind, metadata ?? [], deadline), ct ?? Ct);

    private sealed class EchoService : Echo.EchoBase
    {
        public override async Task<Msg> Unary(Msg request, ServerCallContext context)
        {
            await context.WriteResponseHeadersAsync([new("x-reply", "yes")]);
            var text = context.RequestHeaders.GetValue("x-text");
            var data = context.RequestHeaders.GetValueBytes("x-data-bin");
            return text is null || data is null ? request : new Msg { Text = $"{request.Text}|{text}|{string.Join('-', data)}" };
        }

        public override Task<Msg> Fail(Msg request, ServerCallContext context) =>
            throw new RpcException(new Status(StatusCode.NotFound, "nope"), [new("x-trailer", "t1")]);

        public override async Task<Msg> Slow(Msg request, ServerCallContext context)
        {
            await Task.Delay(Timeout.Infinite, context.CancellationToken);
            return request;
        }

        public override async Task ServerStream(Msg request, IServerStreamWriter<Msg> responseStream, ServerCallContext context)
        {
            for (var i = 0; i < 3; i++)
            {
                await responseStream.WriteAsync(new Msg { Text = request.Text + i });
            }
        }

        public override async Task<Msg> ClientStream(IAsyncStreamReader<Msg> requestStream, ServerCallContext context)
        {
            List<string> parts = [];
            await foreach (var m in requestStream.ReadAllAsync())
            {
                parts.Add(m.Text);
            }

            return new Msg { Text = string.Join(',', parts) };
        }

        public override async Task Bidi(IAsyncStreamReader<Msg> requestStream, IServerStreamWriter<Msg> responseStream, ServerCallContext context)
        {
            await foreach (var m in requestStream.ReadAllAsync())
            {
                await responseStream.WriteAsync(m);
            }
        }
    }

    private sealed class NoCertificates : IClientCertificateProvider
    {
        public Task<ClientCertificateLookup> FindAsync(Uri url, CancellationToken ct) => Task.FromResult(new ClientCertificateLookup(null, null, null));
    }
}
