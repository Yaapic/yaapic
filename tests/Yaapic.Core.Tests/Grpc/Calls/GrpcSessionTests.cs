using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Grpc.Calls;

public class GrpcSessionTests
{
    private const string Source = """
        syntax = "proto3"; package t;
        message Req { string name = 1; }
        message Rep { string msg = 1; }
        service S {
          rpc U(Req) returns (Rep);
          rpc SS(Req) returns (stream Rep);
          rpc CS(stream Req) returns (Rep);
          rpc Bi(stream Req) returns (stream Rep);
        }
        """;

    private static readonly ProtoSchema Schema = new ProtoSchemaLoader(new InMemoryProtoSourceReader().Add("a.proto", Source))
        .LoadAsync(["a.proto"], [], CancellationToken.None).GetAwaiter().GetResult().Schema!;

    private static readonly ProtocolTarget Target = new(new("https://example.test"), [new("X-A", "1")], TimeSpan.FromSeconds(5), []);

    private readonly FakeGrpcInvoker _invoker = new();
    private readonly ManualTimeProvider _time = new(DateTimeOffset.UnixEpoch);
    private readonly MessageLog _log;
    private readonly GrpcSession _session;
    private readonly TaskCompletionSource<GrpcCallResult> _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public GrpcSessionTests()
    {
        _log = new MessageLog(_time);
        _session = new GrpcSession(_invoker, _log, _time);
        _session.Completed += (_, r) => _completed.TrySetResult(r);
    }

    private static ProtoMethod Method(string name) => Schema.FindMethod("t.S/" + name)!;

    private static byte[] Rep(string msg) => ProtoJsonEncoder.Encode(Schema.FindMessage("t.Rep")!, $$"""{"msg":"{{msg}}"}""").Bytes!;

    private Task<GrpcCallResult> Result => _completed.Task.WaitAsync(TimeSpan.FromSeconds(10));

    private string[] Lines => [.. _log.Snapshot().Select(m => $"{m.Direction}|{m.Label}|{m.Text}")];

    [Fact]
    public void Metadata_is_lower_cased_and_decodes_binary_keys()
    {
        var entries = GrpcMetadata.From(
            [new("X-Token", "abc"), new("Trace-Bin", Convert.ToBase64String([1, 2, 3])), new("off", "x", false)], out var skipped);

        Assert.Empty(skipped);
        Assert.Equal(["x-token", "trace-bin"], entries.Select(e => e.Key));
        Assert.Equal("abc", entries[0].Text);
        Assert.Equal(new byte[] { 1, 2, 3 }, entries[1].Binary);
    }

    [Fact]
    public void Metadata_skips_reserved_keys_and_bad_base64()
    {
        var entries = GrpcMetadata.From(
            [new("Content-Type", "x"), new("te", "x"), new("User-Agent", "x"), new("grpc-timeout", "1S"), new(":path", "/"), new("a-bin", "***")],
            out var skipped);

        Assert.Empty(entries);
        Assert.Equal(["content-type", "te", "user-agent", "grpc-timeout", ":path", "a-bin"], skipped);
    }

    [Theory]
    [InlineData(0, "OK")]
    [InlineData(1, "CANCELLED")]
    [InlineData(4, "DEADLINE_EXCEEDED")]
    [InlineData(14, "UNAVAILABLE")]
    [InlineData(16, "UNAUTHENTICATED")]
    [InlineData(17, "CODE_17")]
    [InlineData(-1, "CODE_-1")]
    public void Status_name(int code, string name) => Assert.Equal(name, new GrpcStatus(code, string.Empty).Name);

    [Fact]
    public async Task Unary_success_returns_json_headers_trailers_and_duration()
    {
        _invoker.Call.Headers = [new("h", "1")];
        _invoker.Call.Push(Rep("hi"));

        Assert.Null(await _session.StartAsync(Target, Method("U"), """{"name":"x"}""", null, CancellationToken.None));
        await WaitAsync(() => _log.Snapshot().Any(m => m.Direction == MessageDirection.Received));
        _time.Advance(TimeSpan.FromMilliseconds(120));
        _invoker.Call.Finish(new(0, string.Empty), [new("t", "2")]);
        var result = await Result;

        Assert.Equal("OK", result.Status.Name);
        Assert.Contains("hi", result.ResponseJson);
        Assert.Equal("h", result.Headers[0].Key);
        Assert.Equal("t", result.Trailers[0].Key);
        Assert.Equal(TimeSpan.FromMilliseconds(120), result.Duration);
        Assert.Equal(Rep("hi").Length, result.ResponseBytes);
        Assert.Single(_invoker.Call.Written);
        Assert.True(_invoker.Call.RequestsCompleted);
        Assert.Equal("x-a", _invoker.Targets[0].Metadata[0].Key);
        Assert.Equal("t.S", _invoker.Targets[0].ServiceFullName);
        Assert.Equal("U", _invoker.Targets[0].MethodName);
        Assert.False(_session.IsCalling);
        Assert.Contains("Sent|#1|{\"name\":\"x\"}", Lines); // the pre-queued reply may be logged first
        Assert.Contains("Finished in 120 ms", Lines[^1]);
    }

    [Fact]
    public async Task Unary_error_status_is_reported_with_its_detail()
    {
        _invoker.Call.Finish(new(5, "no such thing"));

        await _session.StartAsync(Target, Method("U"), "{}", null, CancellationToken.None);
        var result = await Result;

        Assert.Equal("NOT_FOUND", result.Status.Name);
        Assert.Null(result.ResponseJson);
        Assert.Contains(Lines, l => l.Contains("NOT_FOUND", StringComparison.Ordinal) && l.Contains("no such thing", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Server_streaming_logs_each_response_then_the_status()
    {
        _invoker.Call.Push(Rep("a"));
        _invoker.Call.Push(Rep("b"));
        _invoker.Call.Finish(new(0, string.Empty));

        await _session.StartAsync(Target, Method("SS"), "{}", null, CancellationToken.None);
        var result = await Result;

        Assert.Null(result.ResponseJson);
        var received = _log.Snapshot().Where(m => m.Direction == MessageDirection.Received).ToArray();
        Assert.Equal(["#1", "#2"], received.Select(m => m.Label));
        Assert.Contains("\"a\"", received[0].Text);
        Assert.Equal(MessageDirection.System, _log.Snapshot()[^2].Direction);
    }

    [Fact]
    public async Task Client_streaming_sends_several_messages_then_end_stream_gives_the_result()
    {
        await _session.StartAsync(Target, Method("CS"), """{"name":"1"}""", null, CancellationToken.None);
        Assert.True(_session.CanSend);
        Assert.Null(await _session.SendAsync("""{"name":"2"}""", CancellationToken.None));
        Assert.False(_invoker.Call.RequestsCompleted);

        // End the stream first: once the call finished the session no longer accepts messages, so ending it would be a no-op.
        await _session.EndStreamAsync();
        _invoker.Call.Push(Rep("done"));
        _invoker.Call.Finish(new(0, string.Empty));
        var result = await Result;

        Assert.Equal(2, _invoker.Call.Written.Count);
        Assert.True(_invoker.Call.RequestsCompleted);
        Assert.False(_session.CanSend);
        Assert.Contains("done", result.ResponseJson);
        Assert.Equal(["#1", "#2"], _log.Snapshot().Where(m => m.Direction == MessageDirection.Sent).Select(m => m.Label));
    }

    [Fact]
    public async Task Client_streaming_with_a_blank_first_message_sends_nothing()
    {
        await _session.StartAsync(Target, Method("CS"), "  ", null, CancellationToken.None);

        Assert.Empty(_invoker.Call.Written);
        Assert.True(_session.CanSend);
        _invoker.Call.Finish(new(0, string.Empty));
        await Result;
    }

    [Fact]
    public async Task Bidi_interleaves_sends_and_responses()
    {
        await _session.StartAsync(Target, Method("Bi"), """{"name":"1"}""", null, CancellationToken.None);
        _invoker.Call.Push(Rep("r1"));
        await WaitAsync(() => _log.Snapshot().Any(m => m.Direction == MessageDirection.Received));
        Assert.Null(await _session.SendAsync("""{"name":"2"}""", CancellationToken.None));
        _invoker.Call.Push(Rep("r2"));
        await WaitAsync(() => _log.Snapshot().Count(m => m.Direction == MessageDirection.Received) == 2);
        _invoker.Call.Finish(new(0, string.Empty));
        await Result;

        Assert.Equal(["Sent|#1", "Received|#1", "Sent|#2", "Received|#2"], Lines.Take(4).Select(l => string.Join('|', l.Split('|').Take(2))));
    }

    [Fact]
    public async Task Encode_error_is_returned_and_nothing_starts()
    {
        var error = await _session.StartAsync(Target, Method("U"), "{ nope", null, CancellationToken.None);

        Assert.NotNull(error);
        Assert.Empty(_invoker.Targets);
        Assert.False(_session.IsCalling);
    }

    [Fact]
    public async Task Start_failure_is_returned()
    {
        _invoker.StartError = new RealtimeConnectException("refused");

        var error = await _session.StartAsync(Target, Method("U"), "{}", null, CancellationToken.None);

        Assert.Contains("refused", error);
        Assert.False(_session.IsCalling);
    }

    [Fact]
    public async Task Send_without_an_open_stream_is_refused()
    {
        Assert.NotNull(await _session.SendAsync("{}", CancellationToken.None));
        await _session.StartAsync(Target, Method("U"), "{}", null, CancellationToken.None);
        Assert.NotNull(await _session.SendAsync("{}", CancellationToken.None));
        _invoker.Call.Finish(new(0, string.Empty));
        await Result;
    }

    [Fact]
    public async Task Cancel_gives_the_cancelled_status()
    {
        await _session.StartAsync(Target, Method("SS"), "{}", null, CancellationToken.None);

        await _session.CancelAsync();
        var result = await Result;

        Assert.Equal("CANCELLED", result.Status.Name);
        Assert.False(_session.IsCalling);
        Assert.True(_invoker.Call.Disposed);
    }

    [Fact]
    public async Task Deadline_is_passed_to_the_invoker()
    {
        _invoker.Call.Finish(new(4, string.Empty));

        await _session.StartAsync(Target, Method("U"), "{}", TimeSpan.FromSeconds(3), CancellationToken.None);
        var result = await Result;

        Assert.Equal(TimeSpan.FromSeconds(3), _invoker.Targets[0].Deadline);
        Assert.Equal("DEADLINE_EXCEEDED", result.Status.Name);
    }

    [Fact]
    public async Task Skipped_metadata_and_unresolved_variables_are_logged()
    {
        var target = Target with { Headers = [new("grpc-timeout", "1S")], Unresolved = ["tok"] };
        _invoker.Call.Finish(new(0, string.Empty));

        await _session.StartAsync(target, Method("U"), "{}", null, CancellationToken.None);
        await Result;

        Assert.Contains(Lines, l => l.Contains("grpc-timeout", StringComparison.Ordinal));
        Assert.Contains(Lines, l => l.Contains("tok", StringComparison.Ordinal));
        Assert.Empty(_invoker.Targets[0].Metadata);
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }
}
