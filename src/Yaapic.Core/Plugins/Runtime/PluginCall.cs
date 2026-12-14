using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>One call of a plugin function.</summary>
/// <param name="PluginId">The plugin id.</param>
/// <param name="PluginVersion">The plugin version.</param>
/// <param name="Language">The language of the entry script.</param>
/// <param name="EntryName">The entry file name, used in error messages and stack traces.</param>
/// <param name="Source">The source of the entry script.</param>
/// <param name="Function">The name of the function to call.</param>
/// <param name="InputJson">The JSON argument passed to the function.</param>
/// <param name="Kind">The kind of call.</param>
/// <param name="Limits">The limits to enforce.</param>
/// <param name="Host">What the script may ask of the application during the call.</param>
public sealed record PluginCall(
    string PluginId,
    string PluginVersion,
    ScriptLanguage Language,
    string EntryName,
    string Source,
    string Function,
    string InputJson,
    PluginCallKind Kind,
    PluginLimits Limits,
    IPluginHost Host);
