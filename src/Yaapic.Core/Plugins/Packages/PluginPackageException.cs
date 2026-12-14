namespace Yaapic.Core.Plugins.Packages;

/// <summary>Thrown when a plugin package cannot be read or breaks the package rules.</summary>
/// <param name="message">The localised message.</param>
public sealed class PluginPackageException(string message) : Exception(message);
