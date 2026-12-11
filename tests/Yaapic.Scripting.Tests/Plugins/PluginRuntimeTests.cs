using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Scripting.Plugins;

namespace Yaapic.Scripting.Tests.Plugins;

public class PluginRuntimeTests
{
    private readonly PluginRuntime _runtime = new();

    private static PluginLimits Limits(TimeSpan? timeout = null, long memory = 64L * 1024 * 1024, int maxResult = 1024 * 1024, int maxConsole = 200) =>
        new(timeout ?? TimeSpan.FromSeconds(5), memory, 10, maxResult, maxConsole, 100);

    private Task<PluginCallResult> Call(string source, string function = "run", string input = "{}", PluginLimits? limits = null, IPluginHost? host = null, CancellationToken? ct = null) =>
        _runtime.CallAsync(
            new PluginCall("acme.demo", "1.2.3", ScriptLanguage.JavaScript, "main.js", source, function, input, PluginCallKind.Auth, limits ?? Limits(), host ?? new FakeHost()),
            ct ?? TestContext.Current.CancellationToken);

    [Fact]
    public async Task Returns_string_object_and_undefined_as_json()
    {
        Assert.Equal("\"hi\"", (await Call("function run(i) { return 'hi'; }")).ResultJson);
        Assert.Equal("{\"a\":2}", (await Call("function run(i) { return { a: i.a + 1 }; }", input: "{\"a\":1}")).ResultJson);
        var none = await Call("function run() { }");
        Assert.True(none.IsSuccess);
        Assert.Equal("null", none.ResultJson);
    }

    [Fact]
    public async Task Awaits_async_functions_and_reports_a_promise_that_never_settles()
    {
        var ok = await Call("async function run() { await Promise.resolve(); return 7; }");
        Assert.Equal("7", ok.ResultJson);
        var stuck = await Call("function run() { return new Promise(() => {}); }");
        Assert.Equal(PluginCallStatus.Failed, stuck.Status);
        Assert.Contains("never settled", stuck.Error);
    }

    [Fact]
    public async Task Missing_function_fails()
    {
        var result = await Call("var x = 1;", "nope");
        Assert.Equal(PluginCallStatus.Failed, result.Status);
        Assert.Equal("The plugin has no function nope.", result.Error);
    }

    [Fact]
    public async Task Thrown_error_carries_the_line_of_the_entry_file()
    {
        var result = await Call("\n\nfunction run() {\n  throw new Error('boom');\n}");
        Assert.Equal(PluginCallStatus.Failed, result.Status);
        Assert.Equal("boom (main.js:4)", result.Error);
    }

    [Fact]
    public async Task Syntax_error_fails()
    {
        var result = await Call("function run( {");
        Assert.Equal(PluginCallStatus.Failed, result.Status);
    }

    [Fact]
    public async Task Infinite_loop_times_out()
    {
        var result = await Call("function run() { while (true) {} }", limits: Limits(TimeSpan.FromMilliseconds(200)));
        Assert.Equal(PluginCallStatus.TimedOut, result.Status);
    }

    [Fact]
    public async Task Memory_limit_is_enforced()
    {
        var result = await Call("function run() { const a = []; while (true) { a.push(new Array(100000).fill(1)); } }", limits: Limits(memory: 8L * 1024 * 1024));
        Assert.Equal(PluginCallStatus.MemoryLimit, result.Status);
    }

    [Fact]
    public async Task Cancellation_stops_the_call()
    {
        using CancellationTokenSource cts = new();
        var task = Call("function run() { while (true) {} }", ct: cts.Token);
        await cts.CancelAsync();
        Assert.Equal(PluginCallStatus.Canceled, (await task).Status);
        Assert.Equal(PluginCallStatus.Canceled, (await Call("function run() {}", ct: cts.Token)).Status);
    }

    [Fact]
    public async Task Result_over_the_limit_fails()
    {
        var result = await Call("function run() { return 'x'.repeat(100); }", limits: Limits(maxResult: 50));
        Assert.Equal(PluginCallStatus.Failed, result.Status);
        Assert.Contains("50 bytes", result.Error);
    }

    [Fact]
    public async Task Console_is_captured_and_capped()
    {
        var result = await Call("function run() { console.warn('a', 1); for (let i = 0; i < 10; i++) console.log('x'.repeat(300)); }", limits: Limits(maxConsole: 3));
        Assert.Equal("a 1", result.Console[0].Message);
        Assert.Equal(ConsoleLevel.Warn, result.Console[0].Level);
        Assert.Equal("plugin:acme.demo", result.Console[0].Origin);
        Assert.Equal(100, result.Console[1].Message.Length);
        Assert.Equal(4, result.Console.Count);
        Assert.Equal("Console output truncated", result.Console[3].Message);
    }

    [Fact]
    public async Task Host_ops_reach_the_host()
    {
        var host = new FakeHost();
        var result = await Call(
            """
            function run() {
              const r = yaapic.http.send({ method: 'POST', url: 'https://a.example/x', headers: { A: 'b' }, body: 'q' });
              return [yaapic.plugin, yaapic.crypto.sha256('a'), yaapic.crypto.hmac('sha1', 'k', 'd'), yaapic.crypto.hmacBase64('sha1', 'k', 'd'),
                yaapic.base64.encode('t'), yaapic.base64.decode('dA=='), yaapic.uuid(), yaapic.time.now(),
                r.status, r.headers.get('x-test'), r.headers.all(), r.body, r.truncated];
            }
            """,
            host: host);
        Assert.Equal(
            "[{\"id\":\"acme.demo\",\"version\":\"1.2.3\",\"apiVersion\":1},\"hash:sha256:a\",\"hmac:sha1:k:d:False\",\"hmac:sha1:k:d:True\",\"b64e:t\",\"b64d:dA==\",\"uuid-1\",42,201,\"1\",{\"X-Test\":\"1\"},\"ok\",true]",
            result.ResultJson);
        Assert.Equal("POST https://a.example/x A=b q", host.LastRequest);
    }

    [Fact]
    public async Task Host_exception_is_a_catchable_error()
    {
        var result = await Call("function run() { try { yaapic.base64.decode('!'); } catch (e) { return e.message; } }");
        Assert.Equal("\"bad base64\"", result.ResultJson);
        var uncaught = await Call("function run() { yaapic.base64.decode('!'); }");
        Assert.Equal(PluginCallStatus.Failed, uncaught.Status);
        Assert.StartsWith("bad base64", uncaught.Error);
    }

    [Fact]
    public async Task Request_script_api_and_engine_modules_do_not_exist()
    {
        var result = await Call("function run() { return [typeof yaapic.request, typeof yaapic.sendRequest, typeof require, typeof std, typeof os, typeof pm]; }");
        Assert.Equal("[\"undefined\",\"undefined\",\"undefined\",\"undefined\",\"undefined\",\"undefined\"]", result.ResultJson);
    }

    [Fact]
    public async Task Calls_share_no_global_state()
    {
        const string Source = "globalThis.n = (globalThis.n ?? 0) + 1; function run() { return globalThis.n; }";
        Assert.Equal("1", (await Call(Source)).ResultJson);
        Assert.Equal("1", (await Call(Source)).ResultJson);
    }

    [Fact]
    public async Task Lua_is_unavailable_for_now()
    {
        Assert.False(_runtime.IsAvailable(ScriptLanguage.Lua, out var reason));
        Assert.Equal("Lua plugins are not supported yet.", reason);
        var call = new PluginCall("p", "1", ScriptLanguage.Lua, "main.lua", "", "run", "{}", PluginCallKind.Auth, Limits(), new FakeHost());
        var result = await _runtime.CallAsync(call, TestContext.Current.CancellationToken);
        Assert.Equal(PluginCallStatus.Unavailable, result.Status);
    }

    private sealed class FakeHost : IPluginHost
    {
        public string? LastRequest { get; private set; }

        public PluginHttpResponse Send(PluginHttpRequest request)
        {
            LastRequest = $"{request.Method} {request.Url} {string.Join(",", request.Headers.Select(h => h.Key + "=" + h.Value))} {request.Body}";
            return new(201, [new KeyValueEntry("X-Test", "1")], "ok", true);
        }

        public string Hash(string algorithm, string text) => $"hash:{algorithm}:{text}";

        public string Hmac(string algorithm, string key, string data, bool base64) => $"hmac:{algorithm}:{key}:{data}:{base64}";

        public string Base64Encode(string text) => "b64e:" + text;

        public string Base64Decode(string text) => text == "!" ? throw new PluginHostException("bad base64") : "b64d:" + text;

        public string NewUuid() => "uuid-1";

        public long NowMilliseconds() => 42;
    }
}
