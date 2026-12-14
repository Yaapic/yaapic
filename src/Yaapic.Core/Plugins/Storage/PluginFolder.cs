using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;

namespace Yaapic.Core.Plugins.Storage;

/// <summary>A plugin folder found in a plugin location.</summary>
/// <param name="Location">Where the folder lives.</param>
/// <param name="Name">The folder name.</param>
/// <param name="Path">The folder path.</param>
/// <param name="Package">The files, or <see langword="null"/> when the folder breaks the package rules.</param>
/// <param name="Problems">Why <paramref name="Package"/> is <see langword="null"/>.</param>
public sealed record PluginFolder(PluginLocation Location, string Name, string Path, PluginPackage? Package, IReadOnlyList<string> Problems);
