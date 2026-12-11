namespace Yaapic.Core.Plugins.Packages;

/// <summary>One file of a plugin package.</summary>
/// <param name="Path">The path relative to the plugin root, with <c>/</c> separators.</param>
/// <param name="Content">The file bytes.</param>
public sealed record PluginFile(string Path, ReadOnlyMemory<byte> Content);
