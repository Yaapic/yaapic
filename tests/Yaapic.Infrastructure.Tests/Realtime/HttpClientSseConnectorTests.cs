using System.Net;
using Yaapic.Core.Certificates;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Sse;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Realtime;

namespace Yaapic.Infrastructure.Tests.Realtime;

public sealed class HttpClientSseConnectorTests : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly int _port = TestPorts.Next();
    private readonly CancellationTokenSource _stop = new();
    private Func<HttpListenerContext, Task> _handler = _ => Task.CompletedTask;
    private Task _accept = Task.CompletedTask;

    public HttpClientSseConnectorTests()
    {
        _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
        _listener.Start();
        _accept = Task.Run(AcceptAsync);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Close();
        _accept.Wait(TimeSpan.FromSeconds(5));
        _stop.Dispose();
    }

    [Fact]
    public async Task Events_arrive_before_the_response_ends()
    {
        var release = new TaskCompletionSource();
        _handler = async context =>
        {
            context.Response.ContentType = "text/event-stream";
            context.Response.SendChunked = true;
            await WriteAsync(context, "data: one\n\n");
            await release.Task.WaitAsync(_stop.Token);
            await WriteAsync(context, "data: two\n\n");
            context.Response.Close();
        };
        await using var stream = await OpenAsync();

        await using var events = new SseReader().ReadAsync(stream.Body, TestContext.Current.CancellationToken).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.True(await events.MoveNextAsync());
        Assert.Equal("one", events.Current.Data);
        release.SetResult();
        Assert.True(await events.MoveNextAsync());
        Assert.Equal("two", events.Current.Data);
        Assert.Equal(200, stream.StatusCode);
    }

    [Fact]
    public async Task Headers_and_last_event_id_reach_the_server()
    {
        HttpListenerRequest? seen = null;
        string?[] values = [];
        _handler = async context =>
        {
            seen = context.Request;
            values = [context.Request.Headers["Accept"], context.Request.Headers["Cache-Control"], context.Request.Headers["X-Test"], context.Request.Headers["Last-Event-ID"]];
            context.Response.ContentType = "text/event-stream";
            await WriteAsync(context, ": hi\n\n");
            context.Response.Close();
        };

        await using var stream = await OpenAsync(headers: [new("X-Test", "abc")], lastEventId: "42");

        Assert.NotNull(seen);
        Assert.Equal(["text/event-stream", "no-cache", "abc", "42"], values);
    }

    [Fact]
    public async Task User_accept_header_is_kept()
    {
        string? accept = null;
        _handler = context =>
        {
            accept = context.Request.Headers["Accept"];
            context.Response.ContentType = "text/event-stream";
            context.Response.Close();
            return Task.CompletedTask;
        };

        await using var stream = await OpenAsync(headers: [new("Accept", "text/event-stream, text/plain")]);

        Assert.Equal("text/event-stream, text/plain", accept);
    }

    [Fact]
    public async Task A_404_reports_the_status_and_an_excerpt()
    {
        _handler = async context =>
        {
            context.Response.StatusCode = 404;
            await WriteAsync(context, "nothing here");
            context.Response.Close();
        };

        var e = await Assert.ThrowsAsync<RealtimeConnectException>(() => OpenAsync());

        Assert.Equal(404, e.HttpStatus);
        Assert.StartsWith("Server answered 404", e.Message, StringComparison.Ordinal);
        Assert.Equal("nothing here", e.BodyExcerpt);
    }

    [Fact]
    public async Task A_plain_text_answer_is_refused()
    {
        _handler = async context =>
        {
            context.Response.ContentType = "text/plain";
            await WriteAsync(context, "hello");
            context.Response.Close();
        };

        var e = await Assert.ThrowsAsync<RealtimeConnectException>(() => OpenAsync());

        Assert.Equal(200, e.HttpStatus);
        Assert.Equal("hello", e.BodyExcerpt);
    }

    [Fact]
    public async Task Connect_times_out_when_the_server_never_answers()
    {
        _handler = _ => Task.Delay(Timeout.Infinite, _stop.Token);

        var e = await Assert.ThrowsAsync<RealtimeConnectException>(() => OpenAsync(timeout: TimeSpan.FromMilliseconds(300)));

        Assert.Null(e.HttpStatus);
        Assert.StartsWith("Timed out", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Disposing_closes_the_server_side_connection()
    {
        var ended = new TaskCompletionSource();
        _handler = async context =>
        {
            context.Response.ContentType = "text/event-stream";
            context.Response.SendChunked = true;
            try
            {
                while (true)
                {
                    await WriteAsync(context, ": ping\n\n");
                    await Task.Delay(50, _stop.Token);
                }
            }
            catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException)
            {
                ended.SetResult();
            }
        };
        var stream = await OpenAsync();

        await stream.DisposeAsync();

        await ended.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    private static async Task WriteAsync(HttpListenerContext context, string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        await context.Response.OutputStream.WriteAsync(bytes);
        await context.Response.OutputStream.FlushAsync();
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await _handler(context);
                }
                catch (Exception e) when (e is OperationCanceledException or HttpListenerException or IOException)
                {
                    // The client went away.
                }
            });
        }
    }

    private Task<ISseStream> OpenAsync(IReadOnlyList<KeyValueEntry>? headers = null, string lastEventId = "", TimeSpan? timeout = null) =>
        new HttpClientSseConnector(new NoCertificates()).OpenAsync(
            new SseOpenRequest(new Uri($"http://127.0.0.1:{_port}/"), headers ?? [], timeout ?? TimeSpan.FromSeconds(10), lastEventId),
            TestContext.Current.CancellationToken);

    private sealed class NoCertificates : IClientCertificateProvider
    {
        public Task<ClientCertificateLookup> FindAsync(Uri url, CancellationToken ct) => Task.FromResult(new ClientCertificateLookup(null, null, null));
    }
}
