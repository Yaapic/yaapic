using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Scripting;
using Yaapic.Scripting.QuickJs;

namespace Yaapic.Scripting.Plugins;

/// <summary>Runs plugin calls on the embedded script engines, routing by language.</summary>
public sealed class PluginRuntime : IPluginRuntime
{
    private readonly QuickJsEngine _javaScript;
    private readonly QuickJsPluginRuntime _javaScriptRuntime;
    private readonly LuaPluginRuntime _luaRuntime;

    /// <summary>Initializes a runtime using the system clock.</summary>
    public PluginRuntime()
        : this(TimeProvider.System)
    {
    }

    /// <summary>Initializes a runtime.</summary>
    /// <param name="time">The clock measuring call durations and stamping console entries.</param>
    public PluginRuntime(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _javaScript = new QuickJsEngine(time);
        _javaScriptRuntime = new QuickJsPluginRuntime(time);
        _luaRuntime = new LuaPluginRuntime(time);
    }

    /// <inheritdoc />
    public bool IsAvailable(ScriptLanguage language, out string? reason)
    {
        return language == ScriptLanguage.JavaScript ? _javaScript.IsAvailable(out reason) : _luaRuntime.IsAvailable(out reason);
    }

    /// <inheritdoc />
    public Task<PluginCallResult> CallAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (!IsAvailable(call.Language, out var reason))
        {
            return Task.FromResult(new PluginCallResult(PluginCallStatus.Unavailable, null, reason, [], TimeSpan.Zero));
        }

        return call.Language == ScriptLanguage.JavaScript ? _javaScriptRuntime.CallAsync(call, ct) : _luaRuntime.CallAsync(call, ct);
    }
}
