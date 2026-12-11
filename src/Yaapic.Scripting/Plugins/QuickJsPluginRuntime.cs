using System.Globalization;
using System.Text;
using System.Text.Json;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Core.Scripting;
using Yaapic.Scripting.QuickJs;

namespace Yaapic.Scripting.Plugins;

/// <summary>
/// The JavaScript half of the plugin runtime: a fresh QuickJS-NG runtime per call on a dedicated thread, with the
/// memory limit, the deadline and cancellation (ADR 0033, 0034).
/// </summary>
internal sealed class QuickJsPluginRuntime(TimeProvider time)
{
    private const int ThreadStackBytes = 2 * 1024 * 1024;
    private const int ScriptStackBytes = 1024 * 1024;
    private const string PreludeName = "yaapic-plugin-prelude";

    /// <summary>Runs a call.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; never faults.</returns>
    public Task<PluginCallResult> CallAsync(PluginCall call, CancellationToken ct)
    {
        TaskCompletionSource<PluginCallResult> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // A dedicated thread, never the pool: host calls (http.send) block it.
        Thread thread = new(() => completion.SetResult(RunGuarded(call, ct)), ThreadStackBytes)
        {
            Name = "yaapic-js-plugin",
            IsBackground = true,
        };
        thread.Start();
        return completion.Task;
    }

    private static string? Read(QuickJsContext context, string expression)
    {
        var read = context.Eval(expression, PreludeName);
        return read.IsSuccess ? read.Value : null;
    }

    private static string Describe(string message, string? stack, string entry) =>
        stack is not null && QuickJsEngine.TryFindUserFrame(stack, entry, out var line, out _)
            ? string.Create(CultureInfo.InvariantCulture, $"{message} ({entry}:{line})")
            : message;

    private PluginCallResult RunGuarded(PluginCall call, CancellationToken ct)
    {
        var start = time.GetTimestamp();
        var limits = call.Limits;
        RunCollector collector = new(new ScriptLimits(limits.Timeout, limits.MemoryLimitBytes, limits.MaxHttpCalls, limits.MaxConsoleEntries, limits.MaxConsoleEntryLength), time, "plugin:" + call.PluginId);
        try
        {
            var (status, json, error) = Execute(call, ct, collector);
            return new(status, json, error, collector.Console, time.GetElapsedTime(start));
        }
        catch (Exception ex)
        {
            // Nothing escapes a call: an unexpected failure is a failed plugin.
            return new(PluginCallStatus.Failed, null, ex.Message, collector.Console, time.GetElapsedTime(start));
        }
    }

    private (PluginCallStatus Status, string? Json, string? Error) Execute(PluginCall call, CancellationToken ct, RunCollector collector)
    {
        var limits = call.Limits;
        if (ct.IsCancellationRequested)
        {
            return (PluginCallStatus.Canceled, null, "Plugin call canceled");
        }

        PluginHostBridge bridge = new(call, collector);
        using QuickJsRuntime runtime = new((nuint)Math.Max(0, limits.MemoryLimitBytes), ScriptStackBytes);
        using var context = runtime.CreateContext();
        context.DefineHostFunction("__hostRaw", bridge.Invoke);
        runtime.Interrupt.SetTimeout(limits.Timeout);
        using var registration = ct.Register(runtime.Interrupt.Cancel);

        var name = JsonSerializer.Serialize(call.Function, HostJsonContext.Default.String);
        var input = JsonSerializer.Serialize(call.InputJson, HostJsonContext.Default.String);
        var invoke = $"__pluginInvoke({name}, {input}).then(v => {{ globalThis.__result = v; }}, e => {{ globalThis.__failure = JSON.stringify({{ m: String(e && e.message !== undefined ? e.message : e), s: e && typeof e.stack === 'string' ? e.stack : null }}); }}); 0";

        JsError? error = null;
        foreach (var (source, file) in new[] { (JsPrelude.Core, PreludeName), (JsPluginPrelude.Source, PreludeName), (call.Source, call.EntryName), (invoke, PreludeName) })
        {
            error = context.Eval(source, file).Error;
            if (error is not null)
            {
                break;
            }
        }

        error ??= runtime.RunPendingJobs();

        if (runtime.Interrupt.Fired)
        {
            return ct.IsCancellationRequested
                ? (PluginCallStatus.Canceled, null, "Plugin call canceled")
                : (PluginCallStatus.TimedOut, null, QuickJsEngine.TimeoutText(limits.Timeout));
        }

        if (error is not null)
        {
            return error.Kind == JsErrorKind.OutOfMemory
                ? (PluginCallStatus.MemoryLimit, null, MemoryText(limits))
                : (PluginCallStatus.Failed, null, Describe(error.Message, error.Stack, call.EntryName));
        }

        var failure = Read(context, "globalThis.__failure ?? ''");
        if (!string.IsNullOrEmpty(failure))
        {
            using var doc = JsonDocument.Parse(failure);
            var message = doc.RootElement.GetProperty("m").GetString() ?? "Unknown error";
            var stack = doc.RootElement.GetProperty("s").GetString();
            return message.Contains("out of memory", StringComparison.Ordinal)
                ? (PluginCallStatus.MemoryLimit, null, MemoryText(limits))
                : (PluginCallStatus.Failed, null, Describe(message, stack, call.EntryName));
        }

        var result = Read(context, "globalThis.__result ?? ''");
        if (string.IsNullOrEmpty(result))
        {
            // No timers exist, so a promise still open once the jobs are drained never settles.
            return (PluginCallStatus.Failed, null, "The plugin call never completed: a promise never settled.");
        }

        return Encoding.UTF8.GetByteCount(result) > limits.MaxResultBytes
            ? (PluginCallStatus.Failed, null, $"The plugin result exceeds the limit of {limits.MaxResultBytes} bytes.")
            : (PluginCallStatus.Succeeded, result, null);
    }

    private static string MemoryText(PluginLimits limits) =>
        $"The plugin exceeded the memory limit of {limits.MemoryLimitBytes / (1024 * 1024)} MiB";
}
