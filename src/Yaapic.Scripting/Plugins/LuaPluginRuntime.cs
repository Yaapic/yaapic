using System.Text;
using System.Text.Json;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Core.Scripting;
using Yaapic.Scripting.Lua;
using Yaapic.Scripting.QuickJs;

namespace Yaapic.Scripting.Plugins;

/// <summary>
/// The Lua half of the plugin runtime: a fresh Lua 5.4 state per call on a dedicated thread, with the memory limit,
/// the deadline and cancellation (ADR 0033, 0034). The result comes back through the <c>plugin.return</c> host op.
/// </summary>
internal sealed class LuaPluginRuntime(TimeProvider time)
{
    private const int ThreadStackBytes = 2 * 1024 * 1024; // Lua also recurses on the C stack
    private const string PreludeName = "yaapic-plugin-prelude";
    private const string ReturnOp = "plugin.return";

    private readonly Lazy<string?> unavailableReason = new(Probe, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Tells whether the native Lua library loads.</summary>
    /// <param name="reason">Why not, when it does not.</param>
    /// <returns><see langword="true"/> when calls can run.</returns>
    public bool IsAvailable(out string? reason)
    {
        reason = unavailableReason.Value;
        return reason is null;
    }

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
            Name = "yaapic-lua-plugin",
            IsBackground = true,
        };
        thread.Start();
        return completion.Task;
    }

    private static string? Probe()
    {
        try
        {
            using LuaState state = new();
            return state.Run("local x = 1", "probe").IsSuccess ? null : "lua54 failed its self-test";
        }
        catch (DllNotFoundException)
        {
            return $"lua54 library not found in {AppContext.BaseDirectory}";
        }
        catch (Exception ex) when (ex is BadImageFormatException or EntryPointNotFoundException or PlatformNotSupportedException or InvalidOperationException)
        {
            return $"lua54 could not be loaded: {ex.Message}";
        }
    }

    private static string MemoryText(PluginLimits limits) =>
        $"The plugin exceeded the memory limit of {limits.MemoryLimitBytes / (1024 * 1024)} MiB";

    private PluginCallResult RunGuarded(PluginCall call, CancellationToken ct)
    {
        var start = time.GetTimestamp();
        var limits = call.Limits;
        RunCollector collector = new(new ScriptLimits(limits.Timeout, limits.MemoryLimitBytes, limits.MaxHttpCalls, limits.MaxConsoleEntries, limits.MaxConsoleEntryLength), time, "plugin:" + call.PluginId);
        try
        {
            var (status, json, error) = Run(call, ct, collector);
            return new(status, json, error, collector.Console, time.GetElapsedTime(start));
        }
        catch (Exception ex)
        {
            // Nothing escapes a call: an unexpected failure is a failed plugin.
            return new(PluginCallStatus.Failed, null, ex.Message, collector.Console, time.GetElapsedTime(start));
        }
    }

    private (PluginCallStatus Status, string? Json, string? Error) Run(PluginCall call, CancellationToken ct, RunCollector collector)
    {
        var limits = call.Limits;
        if (ct.IsCancellationRequested)
        {
            return (PluginCallStatus.Canceled, null, "Plugin call canceled");
        }

        PluginHostBridge bridge = new(call, collector);
        string? returned = null;
        using LuaState state = new(Math.Max(0, limits.MemoryLimitBytes));
        state.DefineHost((op, args) =>
        {
            if (op == ReturnOp)
            {
                returned = JsonSerializer.Deserialize(args, PluginJsonContext.Default.PluginReturnJson)?.Json;
                return "{\"ok\":null}";
            }

            // Failures come back as an err envelope that the prelude raises, so plugins can pcall them.
            return bridge.Invoke(op, args);
        });
        state.SetTimeout(limits.Timeout);
        using var registration = ct.Register(state.Cancel);

        var invoke = $"__pluginInvoke({LuaPrelude.Literal(call.Function)}, {LuaPrelude.Literal(call.InputJson)})";
        var result = LuaResult.Ok;
        foreach (var (source, file) in new[] { (LuaPrelude.Core, PreludeName), (LuaPmJsonPrelude.Source, PreludeName), (LuaPluginPrelude.Source, PreludeName), (call.Source, call.EntryName), (invoke, PreludeName) })
        {
            result = state.Run(source, file);
            if (!result.IsSuccess)
            {
                break;
            }
        }

        switch (result.Error)
        {
            case { Kind: LuaErrorKind.Canceled }:
                return (PluginCallStatus.Canceled, null, "Plugin call canceled");
            case { Kind: LuaErrorKind.Timeout }:
                return (PluginCallStatus.TimedOut, null, QuickJsEngine.TimeoutText(limits.Timeout));
            case { Kind: LuaErrorKind.OutOfMemory }:
                return (PluginCallStatus.MemoryLimit, null, MemoryText(limits));
            case { } error:
                return (PluginCallStatus.Failed, null, error.Message);
        }

        if (returned is null)
        {
            return (PluginCallStatus.Failed, null, "The plugin call did not return a result.");
        }

        return Encoding.UTF8.GetByteCount(returned) > limits.MaxResultBytes
            ? (PluginCallStatus.Failed, null, $"The plugin result exceeds the limit of {limits.MaxResultBytes} bytes.")
            : (PluginCallStatus.Succeeded, returned, null);
    }
}
