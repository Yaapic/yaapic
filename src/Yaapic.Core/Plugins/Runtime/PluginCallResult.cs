using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>The outcome of a plugin call.</summary>
/// <param name="Status">How the call ended.</param>
/// <param name="ResultJson">The JSON result, set when the call succeeded.</param>
/// <param name="Error">The error message, set when the call did not succeed.</param>
/// <param name="Console">The console entries written during the call.</param>
/// <param name="Duration">The wall-clock duration.</param>
public sealed record PluginCallResult(
    PluginCallStatus Status,
    string? ResultJson,
    string? Error,
    IReadOnlyList<ConsoleEntry> Console,
    TimeSpan Duration)
{
    /// <summary>Gets a value indicating whether the call succeeded.</summary>
    public bool IsSuccess => Status == PluginCallStatus.Succeeded;
}
