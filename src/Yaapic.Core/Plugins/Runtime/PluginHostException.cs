namespace Yaapic.Core.Plugins.Runtime;

/// <summary>Thrown by an <see cref="IPluginHost"/> for a refusal or a bad argument; runtimes turn it into a script exception.</summary>
/// <param name="message">The localised message the script sees.</param>
public sealed class PluginHostException(string message) : Exception(message);
