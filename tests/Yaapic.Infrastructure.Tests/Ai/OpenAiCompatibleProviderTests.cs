using System.Net;
using System.Text;
using Yaapic.Core.Ai;
using Yaapic.Infrastructure.Ai;
using Yaapic.TestDoubles;

namespace Yaapic.Infrastructure.Tests.Ai;

public sealed class OpenAiCompatibleProviderTests
{
    private const string Key = "sk-test-secret-key";
    private static readonly Uri Base = new("http://localhost:11434/v1");
    private static readonly DateTimeOffset Start = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    private static readonly AiChatRequest Request = new("gpt-test", "sys", [new AiMessage(AiRole.User, "hi"), new AiMessage(AiRole.Assistant, "yo")], 100);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Data(params string[] chunks) => string.Concat(chunks.Select(c => $"data: {c}\n\n"));

    private static string Chunk(string content, string? finish = null) =>
        $$$"""{"choices":[{"delta":{"content":{{{(content.Length == 0 ? "null" : "\"" + content + "\"")}}}},"finish_reason":{{{(finish is null ? "null" : "\"" + finish + "\"")}}}}]}""";

    private static string OpenAi(string finish) => Data(
        """{"choices":[{"delta":{"role":"assistant","content":""},"finish_reason":null}]}""",
        Chunk("Hel"),
        Chunk("lo"),
        Chunk(string.Empty, finish),
        """{"choices":[],"usage":{"prompt_tokens":12,"completion_tokens":7}}""",
        "[DONE]");

    private static HttpResponseMessage SseResponse(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") };

    private static OpenAiCompatibleProvider Provider(Func<HttpRequestMessage, Task<HttpResponseMessage>> send, string? key = Key, TimeProvider? time = null) =>
        new(new FakeHandler(send), Base, key, time ?? TimeProvider.System);

    private static async Task<List<AiStreamEvent>> Collect(OpenAiCompatibleProvider provider, CancellationToken ct)
    {
        var events = new List<AiStreamEvent>();
        await foreach (var e in provider.StreamAsync(Request, ct))
        {
            events.Add(e);
        }

        return events;
    }

    [Fact]
    public async Task Sends_the_exact_request_with_a_key()
    {
        string? body = null;
        HttpRequestMessage? seen = null;
        using var provider = Provider(async r =>
        {
            seen = r;
            body = await r.Content!.ReadAsStringAsync(Ct);
            return SseResponse(OpenAi("stop"));
        });

        await Collect(provider, Ct);

        Assert.Equal("http://localhost:11434/v1/chat/completions", seen!.RequestUri!.AbsoluteUri);
        Assert.Equal(HttpMethod.Post, seen.Method);
        Assert.Equal("Bearer", seen.Headers.Authorization!.Scheme);
        Assert.Equal(Key, seen.Headers.Authorization.Parameter);
        Assert.Equal(
            """{"model":"gpt-test","messages":[{"role":"system","content":"sys"},{"role":"user","content":"hi"},{"role":"assistant","content":"yo"}],"max_tokens":100,"stream":true,"stream_options":{"include_usage":true}}""",
            body);
    }

    [Fact]
    public async Task Sends_no_authorization_without_a_key()
    {
        HttpRequestMessage? seen = null;
        using var provider = Provider(
            r =>
            {
                seen = r;
                return Task.FromResult(SseResponse(OpenAi("stop")));
            },
            key: null);

        await Collect(provider, Ct);

        Assert.Null(seen!.Headers.Authorization);
    }

    [Fact]
    public async Task Streams_text_usage_and_completion_in_an_openai_stream()
    {
        using var provider = Provider(_ => Task.FromResult(SseResponse(OpenAi("stop"))));

        var events = await Collect(provider, Ct);

        Assert.Equal(
            [
                (AiStreamEvent)new AiTextDelta("Hel"),
                new AiTextDelta("lo"),
                new AiUsage(12, 7),
                new AiCompleted(AiStopReason.EndTurn),
            ],
            events);
    }

    [Fact]
    public async Task An_ollama_stream_without_usage_completes_on_done()
    {
        var body = Data(Chunk("Hi"), Chunk(string.Empty, "stop"), "[DONE]");
        using var provider = Provider(_ => Task.FromResult(SseResponse(body)), key: null);

        var events = await Collect(provider, Ct);

        Assert.Equal([(AiStreamEvent)new AiTextDelta("Hi"), new AiCompleted(AiStopReason.EndTurn)], events);
    }

    [Fact]
    public async Task A_stream_with_a_finish_reason_but_no_done_still_completes()
    {
        var body = Data(Chunk("Hi", "stop"));
        using var provider = Provider(_ => Task.FromResult(SseResponse(body)));

        Assert.Equal(new AiCompleted(AiStopReason.EndTurn), (await Collect(provider, Ct))[^1]);
    }

    [Theory]
    [InlineData("length", AiStopReason.MaxTokens)]
    [InlineData("content_filter", AiStopReason.Refused)]
    [InlineData("tool_calls", AiStopReason.Other)]
    public async Task Maps_the_finish_reason(string reason, AiStopReason expected)
    {
        using var provider = Provider(_ => Task.FromResult(SseResponse(OpenAi(reason))));

        Assert.Equal(new AiCompleted(expected), (await Collect(provider, Ct))[^1]);
    }

    [Theory]
    [InlineData("""{"error":{"message":"boom"}}""")]
    [InlineData("""{"error":"boom"}""")]
    public async Task A_mid_stream_error_is_invalid(string chunk)
    {
        using var provider = Provider(_ => Task.FromResult(SseResponse(Data(chunk))));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.Equal(AiErrorKind.InvalidResponse, ex.Kind);
        Assert.Equal("boom", ex.Message);
    }

    [Fact]
    public async Task A_stream_that_ends_without_a_finish_reason_is_invalid()
    {
        using var provider = Provider(_ => Task.FromResult(SseResponse(Data(Chunk("Hi"), "[DONE]"))));
        using var cut = Provider(_ => Task.FromResult(SseResponse(Data(Chunk("Hi")))));

        var first = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));
        var second = await Assert.ThrowsAsync<AiProviderException>(() => Collect(cut, Ct));

        Assert.Equal(AiErrorKind.InvalidResponse, first.Kind);
        Assert.Equal(AiErrorKind.InvalidResponse, second.Kind);
    }

    [Theory]
    [InlineData(400, AiErrorKind.BadRequest)]
    [InlineData(401, AiErrorKind.Unauthorized)]
    [InlineData(404, AiErrorKind.ModelNotFound)]
    [InlineData(429, AiErrorKind.RateLimited)]
    [InlineData(500, AiErrorKind.ServerError)]
    [InlineData(503, AiErrorKind.Overloaded)]
    public async Task Maps_the_http_status_with_an_object_error(int status, AiErrorKind expected)
    {
        using var provider = Provider(_ =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent("""{"error":{"message":"nope","type":"x"}}""", Encoding.UTF8, "application/json"),
            };
            response.Headers.TryAddWithoutValidation("retry-after", "30");
            return Task.FromResult(response);
        });

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.Equal(expected, ex.Kind);
        Assert.Equal(status, ex.HttpStatus);
        Assert.Equal("nope", ex.Message);
        Assert.Equal(TimeSpan.FromSeconds(30), ex.RetryAfter);
    }

    [Fact]
    public async Task Reads_an_ollama_string_error()
    {
        using var provider = Provider(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("""{"error":"model 'x' not found"}"""),
        }));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.Equal(AiErrorKind.ModelNotFound, ex.Kind);
        Assert.Equal("model 'x' not found", ex.Message);
    }

    [Fact]
    public async Task An_error_body_that_echoes_the_key_is_scrubbed()
    {
        using var provider = Provider(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent($$$"""{"error":{"message":"bad key {{{Key}}}"}}"""),
        }));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.DoesNotContain(Key, ex.Message);
    }

    [Fact]
    public async Task A_silent_stream_times_out()
    {
        var clock = new ManualTimeProvider(Start);
        var first = Encoding.UTF8.GetBytes(Data(Chunk("Hi")));
        using var provider = Provider(
            _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BlockingStream(first)) }),
            time: clock);
        var received = new List<AiStreamEvent>();
        var run = Task.Run(
            async () =>
            {
                await foreach (var e in provider.StreamAsync(Request, Ct))
                {
                    received.Add(e);
                }
            },
            Ct);

        await ManualTimeProvider.WaitUntilAsync(() => received.Count == 1, "the first event", Ct);
        clock.Advance(TimeSpan.FromSeconds(61));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => run);
        Assert.Equal(AiErrorKind.Timeout, ex.Kind);
    }

    [Fact]
    public async Task A_user_cancel_is_not_a_timeout()
    {
        var first = Encoding.UTF8.GetBytes(Data(Chunk("Hi")));
        using var provider = Provider(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BlockingStream(first)) }));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in provider.StreamAsync(Request, cts.Token))
            {
                await cts.CancelAsync();
            }
        });
    }

    [Fact]
    public async Task Lists_the_models_sorted_with_and_without_a_key()
    {
        var auth = new List<string?>();
        var urls = new List<string>();
        using var provider = Provider(r =>
        {
            urls.Add(r.RequestUri!.AbsoluteUri);
            auth.Add(r.Headers.Authorization?.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"object":"list","data":[{"id":"b"},{"id":"a"},{"id":"C"}]}"""),
            });
        });
        using var keyless = Provider(
            r =>
            {
                auth.Add(r.Headers.Authorization?.Parameter);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"data":[]}""") });
            },
            key: null);

        var models = await provider.ListModelsAsync(Ct);
        await keyless.ListModelsAsync(Ct);

        Assert.Equal(["C", "a", "b"], models);
        Assert.Equal(["http://localhost:11434/v1/models"], urls);
        Assert.Equal([Key, null], auth);
    }

    [Fact]
    public async Task Model_listing_maps_http_errors()
    {
        using var provider = Provider(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("{}") }));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.ListModelsAsync(Ct));

        Assert.Equal(AiErrorKind.Unauthorized, ex.Kind);
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }

    /// <summary>Gives its bytes, then blocks until the read is cancelled.</summary>
    private sealed class BlockingStream(byte[] initial) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_position < initial.Length)
            {
                var n = Math.Min(buffer.Length, initial.Length - _position);
                initial.AsMemory(_position, n).CopyTo(buffer);
                _position += n;
                return n;
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
