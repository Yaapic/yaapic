using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Scripting;
using Yaapic.Scripting.QuickJs;

namespace Yaapic.Scripting.Plugins;

/// <summary>Runs plugin calls on the embedded script engines, routing by language.</summary>
public sealed class PluginRuntime : IPluginRuntime
{
    private const string LuaUnavailable = "Lua plugins are not supported yet.";

    private readonly QuickJsEngine _javaScript;
    private readonly QuickJsPluginRuntime _javaScriptRuntime;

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
    }

    /// <inheritdoc />
    public bool IsAvailable(ScriptLanguage language, out string? reason)
    {
        if (language == ScriptLanguage.JavaScript)
        {
            return _javaScript.IsAvailable(out reason);
        }

        reason = LuaUnavailable;
        return false;
    }

    /// <inheritdoc />
    public Task<PluginCallResult> CallAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (!IsAvailable(call.Language, out var reason))
        {
            return Task.FromResult(new PluginCallResult(PluginCallStatus.Unavailable, null, reason, [], TimeSpan.Zero));
        }

        return _javaScriptRuntime.CallAsync(call, ct);
    }
}
