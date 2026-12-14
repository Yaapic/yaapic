using System.Net;
using System.Text;
using Yaapic.Core.Ai;
using Yaapic.Infrastructure.Ai;
using Yaapic.TestDoubles;

namespace Yaapic.Infrastructure.Tests.Ai;

public sealed class AnthropicMessagesProviderTests
{
    private const string Key = "sk-test-secret-key";
    private static readonly Uri Base = new("https://api.example.test/");
    private static readonly DateTimeOffset Start = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly AiChatRequest Request = new("claude-test", "sys", [new AiMessage(AiRole.User, "hi"), new AiMessage(AiRole.Assistant, "yo")], 100);

    private static string Sse(params (string Type, string Json)[] events) =>
        string.Concat(events.Select(e => $"event: {e.Type}\ndata: {e.Json}\n\n"));

    private static string Normal(string stopReason) => Sse(
        ("message_start", """{"type":"message_start","message":{"usage":{"input_tokens":12,"output_tokens":1}}}"""),
        ("ping", """{"type":"ping"}"""),
        ("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"thinking_delta","thinking":"hmm"}}"""),
        ("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Hel"}}"""),
        ("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"lo"}}"""),
        ("message_delta", $$$"""{"type":"message_delta","delta":{"stop_reason":"{{{stopReason}}}"},"usage":{"output_tokens":7}}"""),
        ("message_stop", """{"type":"message_stop"}"""));

    private static HttpResponseMessage SseResponse(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") };

    private static AnthropicMessagesProvider Provider(Func<HttpRequestMessage, Task<HttpResponseMessage>> send, TimeProvider? time = null) =>
        new(new FakeHandler(send), Base, Key, time ?? TimeProvider.System);

    private static async Task<List<AiStreamEvent>> Collect(AnthropicMessagesProvider provider, CancellationToken ct)
    {
        var events = new List<AiStreamEvent>();
        await foreach (var e in provider.StreamAsync(Request, ct))
        {
            events.Add(e);
        }

        return events;
    }

    [Fact]
    public async Task Sends_the_exact_request()
    {
        string? body = null;
        HttpRequestMessage? seen = null;
        using var provider = Provider(async r =>
        {
            seen = r;
            body = await r.Content!.ReadAsStringAsync(Ct);
            return SseResponse(Normal("end_turn"));
        });

        await Collect(provider, Ct);

        Assert.Equal("https://api.example.test/v1/messages", seen!.RequestUri!.AbsoluteUri);
        Assert.Equal(HttpMethod.Post, seen.Method);
        Assert.Equal(Key, seen.Headers.GetValues("x-api-key").Single());
        Assert.Equal("2026-10-21", seen.Headers.GetValues("anthropic-version").Single());
        Assert.Equal("text/event-stream", seen.Headers.Accept.Single().MediaType);
        Assert.Equal(
            """{"model":"claude-test","max_tokens":100,"system":"sys","messages":[{"role":"user","content":"hi"},{"role":"assistant","content":"yo"}],"stream":true}""",
            body);
    }

    [Fact]
    public async Task Streams_text_usage_and_completion()
    {
        using var provider = Provider(_ => Task.FromResult(SseResponse(Normal("end_turn"))));

        var events = await Collect(provider, Ct);

        Assert.Equal(
            [
                new AiUsage(12, 1),
                (AiStreamEvent)new AiTextDelta("Hel"),
                new AiTextDelta("lo"),
                new AiUsage(null, 7),
                new AiCompleted(AiStopReason.EndTurn),
            ],
            events);
    }

    [Theory]
    [InlineData("refusal", AiStopReason.Refused)]
    [InlineData("max_tokens", AiStopReason.MaxTokens)]
    [InlineData("stop_sequence", AiStopReason.EndTurn)]
    [InlineData("tool_use", AiStopReason.Other)]
    public async Task Maps_the_stop_reason(string reason, AiStopReason expected)
    {
        using var provider = Provider(_ => Task.FromResult(SseResponse(Normal(reason))));

        Assert.Equal(new AiCompleted(expected), (await Collect(provider, Ct))[^1]);
    }

    [Theory]
    [InlineData("overloaded_error", AiErrorKind.Overloaded)]
    [InlineData("rate_limit_error", AiErrorKind.RateLimited)]
    [InlineData("api_error", AiErrorKind.ServerError)]
    [InlineData("weird_error", AiErrorKind.InvalidResponse)]
    public async Task Maps_a_mid_stream_error(string type, AiErrorKind expected)
    {
        var body = Sse(("error", $$$"""{"type":"error","error":{"type":"{{{type}}}","message":"boom"}}"""));
        using var provider = Provider(_ => Task.FromResult(SseResponse(body)));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.Equal(expected, ex.Kind);
        Assert.Equal("boom", ex.Message);
    }

    [Fact]
    public async Task A_stream_that_ends_early_is_invalid()
    {
        var body = Sse(("message_start", """{"type":"message_start","message":{"usage":{"input_tokens":1}}}"""));
        using var provider = Provider(_ => Task.FromResult(SseResponse(body)));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.Equal(AiErrorKind.InvalidResponse, ex.Kind);
        Assert.Equal("The answer ended early.", ex.Message);
    }

    [Theory]
    [InlineData(400, AiErrorKind.BadRequest)]
    [InlineData(401, AiErrorKind.Unauthorized)]
    [InlineData(403, AiErrorKind.Forbidden)]
    [InlineData(404, AiErrorKind.ModelNotFound)]
    [InlineData(413, AiErrorKind.RequestTooLarge)]
    [InlineData(429, AiErrorKind.RateLimited)]
    [InlineData(500, AiErrorKind.ServerError)]
    [InlineData(502, AiErrorKind.ServerError)]
    [InlineData(529, AiErrorKind.Overloaded)]
    public async Task Maps_the_http_status(int status, AiErrorKind expected)
    {
        using var provider = Provider(_ =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent("""{"type":"error","error":{"type":"x","message":"nope"}}""", Encoding.UTF8, "application/json"),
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
    public async Task Retry_after_is_capped_and_accepts_a_date_and_the_reason_phrase_is_the_fallback()
    {
        var clock = new ManualTimeProvider(Start);
        var call = 0;
        using var provider = Provider(
            _ =>
            {
                var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests) { ReasonPhrase = "Slow down", Content = new StringContent("not json") };
                response.Headers.TryAddWithoutValidation("retry-after", call++ == 0 ? "99999" : Start.AddSeconds(90).ToString("R"));
                return Task.FromResult(response);
            },
            clock);

        var first = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));
        var second = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.Equal(TimeSpan.FromMinutes(10), first.RetryAfter);
        Assert.Equal("Slow down", first.Message);
        Assert.Equal(TimeSpan.FromSeconds(90), second.RetryAfter);
    }

    [Fact]
    public async Task A_silent_stream_times_out()
    {
        var clock = new ManualTimeProvider(Start);
        var first = Encoding.UTF8.GetBytes(Sse(("message_start", """{"type":"message_start","message":{"usage":{"input_tokens":1}}}""")));
        using var provider = Provider(
            _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BlockingStream(first)) }),
            clock);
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
        var first = Encoding.UTF8.GetBytes(Sse(("message_start", """{"type":"message_start","message":{"usage":{"input_tokens":1}}}""")));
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
    public async Task A_connection_failure_is_a_network_error_without_the_key()
    {
        using var provider = Provider(_ => throw new HttpRequestException($"cannot reach host with {Key}"));

        var ex = await Assert.ThrowsAsync<AiProviderException>(() => Collect(provider, Ct));

        Assert.Equal(AiErrorKind.Network, ex.Kind);
        Assert.DoesNotContain(Key, ex.Message);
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
    public async Task Lists_the_models_in_order()
    {
        var urls = new List<string>();
        using var provider = Provider(r =>
        {
            urls.Add(r.RequestUri!.PathAndQuery);
            Assert.Equal(Key, r.Headers.GetValues("x-api-key").Single());
            var json = urls.Count == 1
                ? """{"data":[{"id":"a"},{"id":"b"}],"has_more":true,"last_id":"b"}"""
                : """{"data":[{"id":"c"}],"has_more":false,"last_id":"c"}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        });

        var models = await provider.ListModelsAsync(Ct);

        Assert.Equal(["a", "b", "c"], models);
        Assert.Equal(["/v1/models?limit=100", "/v1/models?limit=100&after_id=b"], urls);
    }

    [Fact]
    public async Task Model_paging_stops_after_five_pages()
    {
        var calls = 0;
        using var provider = Provider(_ =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$$"""{"data":[{"id":"m{{{calls}}}"}],"has_more":true,"last_id":"m{{{calls}}}"}"""),
            });
        });

        var models = await provider.ListModelsAsync(Ct);

        Assert.Equal(5, calls);
        Assert.Equal(5, models.Count);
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
