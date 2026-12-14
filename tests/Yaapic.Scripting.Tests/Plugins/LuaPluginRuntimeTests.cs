using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Scripting;
using Yaapic.Scripting.Plugins;

namespace Yaapic.Scripting.Tests.Plugins;

public class LuaPluginRuntimeTests
{
    private readonly PluginRuntime _runtime = new();

    private static PluginLimits Limits(TimeSpan? timeout = null, long memory = 64L * 1024 * 1024, int maxResult = 1024 * 1024, int maxConsole = 200) =>
        new(timeout ?? TimeSpan.FromSeconds(5), memory, 10, maxResult, maxConsole, 100);

    private Task<PluginCallResult> Call(string source, string function = "run", string input = "{}", PluginLimits? limits = null, IPluginHost? host = null, CancellationToken? ct = null, ScriptLanguage language = ScriptLanguage.Lua) =>
        _runtime.CallAsync(
            new PluginCall("acme.demo", "1.2.3", language, language == ScriptLanguage.Lua ? "main.lua" : "main.js", source, function, input, PluginCallKind.Auth, limits ?? Limits(), host ?? new PluginRuntimeTests.FakeHost()),
            ct ?? TestContext.Current.CancellationToken);

    [Fact]
    public void Is_available() =>
        Assert.True(_runtime.IsAvailable(ScriptLanguage.Lua, out var reason), reason);

    [Fact]
    public async Task Returns_string_table_and_nil_as_json()
    {
        Assert.Equal("\"hi\"", (await Call("function run(i) return 'hi' end")).ResultJson);
        Assert.Equal("{\"a\":2}", (await Call("function run(i) return { a = i.a + 1 } end", input: "{\"a\":1}")).ResultJson);
        Assert.Equal("[1,2]", (await Call("function run() return { 1, 2 } end")).ResultJson);
        var none = await Call("function run() end");
        Assert.True(none.IsSuccess);
        Assert.Equal("null", none.ResultJson);
    }

    [Fact]
    public async Task Missing_function_fails()
    {
        var result = await Call("x = 1", "nope");
        Assert.Equal(PluginCallStatus.Failed, result.Status);
        Assert.Equal("The plugin has no function nope.", result.Error);
    }

    [Fact]
    public async Task Thrown_error_carries_the_line_of_the_entry_file()
    {
        var result = await Call("\n\nfunction run()\n  error('boom')\nend");
        Assert.Equal(PluginCallStatus.Failed, result.Status);
        Assert.Equal("main.lua:4: boom", result.Error);
    }

    [Fact]
    public async Task Syntax_error_fails()
    {
        Assert.Equal(PluginCallStatus.Failed, (await Call("function run( ")).Status);
    }

    [Fact]
    public async Task Infinite_loop_times_out()
    {
        var result = await Call("function run() while true do end end", limits: Limits(TimeSpan.FromMilliseconds(200)));
        Assert.Equal(PluginCallStatus.TimedOut, result.Status);
    }

    [Fact]
    public async Task Memory_limit_is_enforced()
    {
        var result = await Call("function run() local t = {} while true do t[#t + 1] = string.rep('x', 100000) end end", limits: Limits(memory: 8L * 1024 * 1024));
        Assert.Equal(PluginCallStatus.MemoryLimit, result.Status);
    }

    [Fact]
    public async Task Cancellation_stops_the_call()
    {
        using CancellationTokenSource cts = new();
        var task = Call("function run() while true do end end", ct: cts.Token);
        await cts.CancelAsync();
        Assert.Equal(PluginCallStatus.Canceled, (await task).Status);
        Assert.Equal(PluginCallStatus.Canceled, (await Call("function run() end", ct: cts.Token)).Status);
    }

    [Fact]
    public async Task Result_over_the_limit_fails()
    {
        var result = await Call("function run() return string.rep('x', 100) end", limits: Limits(maxResult: 50));
        Assert.Equal(PluginCallStatus.Failed, result.Status);
        Assert.Contains("50 bytes", result.Error);
    }

    [Fact]
    public async Task Console_is_captured_and_capped()
    {
        var result = await Call("function run() console.warn('a', 1) for i = 1, 10 do console.log(string.rep('x', 300)) end end", limits: Limits(maxConsole: 3));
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
        var host = new PluginRuntimeTests.FakeHost();
        var result = await Call(
            """
            function run()
              local r = yaapic.http.send({ method = 'POST', url = 'https://a.example/x', headers = { A = 'b' }, body = 'q' })
              return yaapic.json.array({ yaapic.plugin, yaapic.crypto.sha256('a'), yaapic.crypto.hmac('sha1', 'k', 'd'), yaapic.crypto.hmacBase64('sha1', 'k', 'd'),
                yaapic.base64.encode('t'), yaapic.base64.decode('dA=='), yaapic.uuid(), yaapic.time.now(),
                r.status, r.headers.get('x-test'), r.headers.all(), r.body, r.truncated })
            end
            """,
            host: host);
        Assert.Equal(
            "[{\"apiVersion\":1,\"id\":\"acme.demo\",\"version\":\"1.2.3\"},\"hash:sha256:a\",\"hmac:sha1:k:d:False\",\"hmac:sha1:k:d:True\",\"b64e:t\",\"b64d:dA==\",\"uuid-1\",42,201,\"1\",{\"X-Test\":\"1\"},\"ok\",true]",
            result.ResultJson);
        Assert.Equal("POST https://a.example/x A=b q", host.LastRequest);
    }

    [Fact]
    public async Task Host_error_is_catchable_with_pcall()
    {
        var result = await Call("function run() local ok, e = pcall(yaapic.base64.decode, '!') return e end");
        Assert.Equal("\"bad base64\"", result.ResultJson);
        var uncaught = await Call("function run() yaapic.base64.decode('!') end");
        Assert.Equal(PluginCallStatus.Failed, uncaught.Status);
        Assert.StartsWith("bad base64", uncaught.Error);
    }

    [Fact]
    public async Task Request_script_api_and_unsafe_libraries_do_not_exist()
    {
        var result = await Call("function run() return { type(yaapic.request), type(yaapic.sendRequest), type(require), type(io), type(os), type(pm), type(dofile), type(loadfile) } end");
        Assert.Equal("[\"nil\",\"nil\",\"nil\",\"nil\",\"nil\",\"nil\",\"nil\",\"nil\"]", result.ResultJson);
    }

    [Fact]
    public async Task Load_is_unavailable_so_binary_chunks_cannot_run()
    {
        var result = await Call("function run() return type(load) .. type(loadstring) end");
        Assert.Equal("\"nilnil\"", result.ResultJson);
    }

    [Fact]
    public async Task Calls_share_no_global_state()
    {
        const string Source = "n = (n or 0) + 1 function run() return n end";
        Assert.Equal("1", (await Call(Source)).ResultJson);
        Assert.Equal("1", (await Call(Source)).ResultJson);
    }

    [Fact]
    public async Task Same_code_generator_gives_the_same_result_in_both_languages()
    {
        const string Input = "{\"method\":\"GET\",\"url\":\"https://a.example/x\"}";
        var js = await Call("function run(r) { return r.method + ' ' + r.url; }", input: Input, language: ScriptLanguage.JavaScript);
        var lua = await Call("function run(r) return r.method .. ' ' .. r.url end", input: Input);
        Assert.Equal("\"GET https://a.example/x\"", js.ResultJson);
        Assert.Equal(js.ResultJson, lua.ResultJson);
    }
}
