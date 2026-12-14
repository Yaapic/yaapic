using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Yaapic.Scripting.Lua;
using Yaapic.Scripting.QuickJs;
using static Scripts;

// Throwaway spike M9-32: plugin calls (prelude, entry script, named function, JSON in and out, blocking host op) on
// QuickJS-NG and Lua under Native AOT. Production code is only referenced, never changed.
const string ReqJson = """{"method":"POST","url":"https://api.example.com/items?id=42"}""";
const int ThreadStack = 2 * 1024 * 1024;
const int ScriptStack = 1024 * 1024;
const long Mib = 1024 * 1024;

var pad2 = args.Contains("--quick") ? 100 : 1000;
Console.WriteLine($"# spike M9-32  rid={System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier}  calls={pad2}");

string JsEntry(int bytes) => JsCore + Filler(bytes, i => $"function filler{i}(a, b) {{ var x = a * b + {i}; if (x > 10) {{ return String(x).slice(0, 3) + 'abc'; }} return [a, b].join(','); }}\n");
string LuaEntry(int bytes) => LuaCore + Filler(bytes, i => $"function filler{i}(a, b) local x = a * b + {i}; if x > 10 then return tostring(x):sub(1, 3) .. 'abc' end return a .. ',' .. b end\n");

static string Filler(int bytes, Func<int, string> line)
{
    StringBuilder sb = new();
    for (var i = 0; sb.Length < bytes; i++)
    {
        sb.Append(line(i));
    }

    return sb.ToString();
}

// A host the plugin reaches through __host(op, text): sha256, a blocking op, the result channel.
string? returned = null;
string HostOp(string op, string arg)
{
    switch (op)
    {
        case "sha256": return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(arg)));
        case "sleep": Thread.Sleep(50); return "ok";
        case "plugin.return": returned = arg; return "null";
        default: return ""; // console.plain and friends
    }
}

T OnThread<T>(Func<T> work)
{
    T result = default!;
    Thread t = new(() => result = work(), ThreadStack) { IsBackground = true };
    t.Start();
    t.Join();
    return result;
}

// One call: fresh runtime, prelude, entry, named function call. Returns (value or error text, kind).
(string Text, string Kind) JsCall(string entry, string fn, TimeSpan timeout, long memory, bool async = false)
{
    using QuickJsRuntime runtime = new((nuint)memory, ScriptStack);
    using var context = runtime.CreateContext();
    context.DefineHostFunction("__host", HostOp);
    runtime.Interrupt.SetTimeout(timeout);
    var r = context.Eval(PluginJsPrelude, "plugin-prelude");
    if (r.IsSuccess)
    {
        r = context.Eval(entry, "plugin-entry");
    }

    if (r.IsSuccess)
    {
        if (async)
        {
            r = context.Eval($"globalThis.__r = undefined; Promise.resolve(__call('{fn}', {ReqJson})).then(v => {{ __r = JSON.stringify(v); }}); 0");
            if (r.IsSuccess)
            {
                var jobs = runtime.RunPendingJobs();
                r = jobs is null ? context.Eval("__r") : new JsResult(null, jobs);
            }
        }
        else
        {
            r = context.Eval($"JSON.stringify(__call('{fn}', {ReqJson}))");
        }
    }

    return r.Error is { } e ? (e.Message, e.Kind.ToString()) : (r.Value ?? "undefined", "Ok");
}

(string Text, string Kind) LuaCall(string entry, string fn, TimeSpan timeout, long memory)
{
    returned = null;
    using LuaState state = new(memory);
    state.DefineHost(HostOp);
    state.SetTimeout(timeout);
    var r = state.Run(Yaapic.Scripting.Lua.LuaPrelude.Core, "core");
    foreach (var (src, name) in new[] { (LuaPmJsonPrelude.Source, "json"), (LuaPlugPrelude, "plugin-prelude"), (entry, "plugin-entry"), ($"local req = yaapic.json.decode([==[{ReqJson}]==]); __host('plugin.return', yaapic.json.encode(__call('{fn}', req)))", "call") })
    {
        if (!r.IsSuccess)
        {
            break;
        }

        r = state.Run(src, name);
    }

    return r.Error is { } e ? (e.Message, e.Kind.ToString()) : (returned ?? "undefined", "Ok");
}

static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

(double Median, double P95) Bench(int n, Func<(string, string)> call)
{
    var times = new double[n];
    for (var i = 0; i < n; i++)
    {
        var t0 = Stopwatch.GetTimestamp();
        var (text, kind) = call();
        times[i] = Ms(Stopwatch.GetTimestamp() - t0);
        if (kind != "Ok" || !text.Contains("POST", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"unexpected result {kind}: {text}");
        }
    }

    Array.Sort(times);
    return (times[n / 2], times[(int)(n * 0.95)]);
}

foreach (var lang in new[] { "js", "lua" })
{
    Console.WriteLine($"== {lang}");
    Func<string, string, TimeSpan, long, (string, string)> run = lang == "js"
        ? (entry, fn, to, mem) => JsCall(entry, fn, to, mem)
        : LuaCall;
    var small = lang == "js" ? JsEntry(2 * 1024) : LuaEntry(2 * 1024);
    var big = lang == "js" ? JsEntry(200 * 1024) : LuaEntry(200 * 1024);
    var tl = TimeSpan.FromSeconds(2);

    // 1. one call, cold (first in the process for this engine, includes library load)
    var t0 = Stopwatch.GetTimestamp();
    var first = OnThread(() => run(small, "generate", tl, 64 * Mib));
    Console.WriteLine($"1 first call: {Ms(Stopwatch.GetTimestamp() - t0):0.00} ms -> {first.Item2} {first.Item1}");

    // 2. many calls, each on a fresh dedicated thread like the engines do
    foreach (var (label, entry) in new[] { ("2 KiB", small), ("200 KiB", big) })
    {
        var (med, p95) = Bench(pad2, () => OnThread(() => run(entry, "generate", tl, 64 * Mib)));
        Console.WriteLine($"2 {pad2} calls, {label} entry ({entry.Length} chars): median {med:0.000} ms, p95 {p95:0.000} ms");
    }

    // 3. blocking host op
    t0 = Stopwatch.GetTimestamp();
    var blocked = OnThread(() => run(small, "blocking", tl, 64 * Mib));
    Console.WriteLine($"3 blocking 50 ms op: {Ms(Stopwatch.GetTimestamp() - t0):0.00} ms -> {blocked.Item2} {blocked.Item1}");

    // 4. async (JS only)
    if (lang == "js")
    {
        t0 = Stopwatch.GetTimestamp();
        var asy = OnThread(() => JsCall(small, "asyncGenerate", tl, 64 * Mib, async: true));
        Console.WriteLine($"4 async function: {Ms(Stopwatch.GetTimestamp() - t0):0.00} ms -> {asy.Item2} {asy.Item1}");
    }
    else
    {
        Console.WriteLine("4 async function: n/a (Lua has no async)");
    }

    // 5. failure modes
    var missing = OnThread(() => run(small, "nope", tl, 64 * Mib));
    Console.WriteLine($"5a missing function: {missing.Item2}: {missing.Item1}");
    t0 = Stopwatch.GetTimestamp();
    var spin = OnThread(() => run(small, "spin", TimeSpan.FromSeconds(1), 64 * Mib));
    Console.WriteLine($"5b infinite loop, 1 s deadline: {Ms(Stopwatch.GetTimestamp() - t0):0} ms -> {spin.Item2}: {spin.Item1}");
    t0 = Stopwatch.GetTimestamp();
    var mem = OnThread(() => run(small, "alloc", tl, 64 * Mib));
    Console.WriteLine($"5c 200 MiB allocation, 64 MiB limit: {Ms(Stopwatch.GetTimestamp() - t0):0} ms -> {mem.Item2}: {mem.Item1}");
    var after = OnThread(() => run(small, "generate", tl, 64 * Mib));
    Console.WriteLine($"5d call after the failures: {after.Item2} {after.Item1}");
}

return 0;
