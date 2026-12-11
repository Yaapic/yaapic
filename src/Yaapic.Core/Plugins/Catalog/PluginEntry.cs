using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;

namespace Yaapic.Core.Plugins.Catalog;

/// <summary>One installed plugin folder with its computed state.</summary>
/// <param name="Location">Where the plugin is installed.</param>
/// <param name="FolderName">The folder name.</param>
/// <param name="FolderPath">The folder path.</param>
/// <param name="Manifest">The manifest, or <see langword="null"/> when it could not be read.</param>
/// <param name="Package">The files, or <see langword="null"/> when the folder breaks the package rules.</param>
/// <param name="ContentHash">The content hash of the files, or <see langword="null"/> without a package.</param>
/// <param name="State">The state.</param>
/// <param name="Reason">A one-line explanation of the state for the list, if any.</param>
/// <param name="Problems">Manifest or package errors, then warnings.</param>
/// <param name="Approval">The stored approval, if any.</param>
/// <param name="NewHosts">The declared network hosts the user has not granted.</param>
/// <param name="Id">The manifest id, else the folder name.</param>
/// <param name="StateKey">The key of the plugin in the state store.</param>
public sealed record PluginEntry(
    PluginLocation Location,
    string FolderName,
    string FolderPath,
    PluginManifest? Manifest,
    PluginPackage? Package,
    string? ContentHash,
    PluginState State,
    string? Reason,
    IReadOnlyList<string> Problems,
    PluginApproval? Approval,
    IReadOnlyList<string> NewHosts,
    string Id,
    string StateKey);
