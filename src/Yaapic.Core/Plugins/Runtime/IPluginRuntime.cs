using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>Calls a function of a plugin script in a fresh, sandboxed runtime.</summary>
/// <remarks>
/// An implementation never throws for plugin problems (script errors, limits, missing function, bad result): they come back as a
/// <see cref="PluginCallResult"/>. Only a null argument throws. An input over <see cref="PluginLimits.MaxInputBytes"/> fails
/// without running, and a result over <see cref="PluginLimits.MaxResultBytes"/> fails with the "returned more than" message.
/// </remarks>
public interface IPluginRuntime
{
    /// <summary>Tells whether a language can run plugin calls.</summary>
    /// <param name="language">The language.</param>
    /// <param name="reason">When unavailable, why; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when calls in that language can run.</returns>
    bool IsAvailable(ScriptLanguage language, out string? reason);

    /// <summary>Runs a plugin call.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; never throws for plugin problems.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="call"/> is null.</exception>
    Task<PluginCallResult> CallAsync(PluginCall call, CancellationToken ct);
}
