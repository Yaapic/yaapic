using Yaapic.Core.Plugins.Permissions;
using Yaapic.Core.Updates;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Plugins.Manifest;

/// <summary>The typed content of a <c>plugin.yaml</c> file.</summary>
/// <param name="ApiVersion">The plugin API version (always 1 in this version).</param>
/// <param name="Id">The reverse-DNS plugin id.</param>
/// <param name="Name">The display name.</param>
/// <param name="Version">The plugin version.</param>
/// <param name="Publisher">The publisher, shown as not verified.</param>
/// <param name="Description">The description, empty when absent.</param>
/// <param name="Homepage">The https home page, if any.</param>
/// <param name="License">The licence text, if any.</param>
/// <param name="YaapicRange">The Yaapic versions the plugin supports.</param>
/// <param name="Runtime">The script runtime, null for a snippet-only plugin.</param>
/// <param name="Network">The hosts the plugin asks to reach.</param>
/// <param name="Contributes">What the plugin adds to Yaapic.</param>
public sealed record PluginManifest(
    int ApiVersion,
    string Id,
    string Name,
    AppVersion Version,
    string Publisher,
    string Description,
    string? Homepage,
    string? License,
    VersionRange YaapicRange,
    PluginRuntimeSpec? Runtime,
    IReadOnlyList<HostPattern> Network,
    ManifestContributions Contributes)
{
    /// <summary>Builds the id by which the rest of Yaapic knows a contribution.</summary>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="contributionId">The contribution id.</param>
    /// <returns><c>plugin:&lt;pluginId&gt;/&lt;contributionId&gt;</c>.</returns>
    public static string GlobalId(string pluginId, string contributionId) => $"plugin:{pluginId}/{contributionId}";
}

/// <summary>The script runtime of a plugin.</summary>
/// <param name="Language">The script language.</param>
/// <param name="Entry">The relative path of the entry script.</param>
public sealed record PluginRuntimeSpec(ScriptLanguage Language, string Entry);

/// <summary>Everything a plugin contributes.</summary>
/// <param name="CodeGenerators">The code generators.</param>
/// <param name="Importers">The importers.</param>
/// <param name="Exporters">The exporters.</param>
/// <param name="AuthMethods">The authentication methods.</param>
/// <param name="Snippets">The script snippets.</param>
public sealed record ManifestContributions(
    IReadOnlyList<CodeGeneratorContribution> CodeGenerators,
    IReadOnlyList<ImporterContribution> Importers,
    IReadOnlyList<ExporterContribution> Exporters,
    IReadOnlyList<AuthMethodContribution> AuthMethods,
    IReadOnlyList<SnippetContribution> Snippets)
{
    /// <summary>Gets a value indicating whether any contribution calls a plugin function (so a runtime is needed).</summary>
    public bool HasScripted => CodeGenerators.Count + Importers.Count + Exporters.Count + AuthMethods.Count > 0;
}

/// <summary>A code generation target.</summary>
/// <param name="Id">The contribution id.</param>
/// <param name="Name">The display name.</param>
/// <param name="EditorLanguage">The code editor language id used for highlighting.</param>
/// <param name="Function">The plugin function to call.</param>
public sealed record CodeGeneratorContribution(string Id, string Name, string EditorLanguage, string Function);

/// <summary>An importer.</summary>
/// <param name="Id">The contribution id.</param>
/// <param name="Name">The display name.</param>
/// <param name="Sniff">The optional detection function.</param>
/// <param name="Function">The import function.</param>
public sealed record ImporterContribution(string Id, string Name, string? Sniff, string Function);

/// <summary>An exporter.</summary>
/// <param name="Id">The contribution id.</param>
/// <param name="Name">The display name.</param>
/// <param name="FileExtension">The file extension, with its leading dot.</param>
/// <param name="RequiresCollection">Whether the export needs a whole collection.</param>
/// <param name="Function">The export function.</param>
public sealed record ExporterContribution(string Id, string Name, string FileExtension, bool RequiresCollection, string Function);

/// <summary>An authentication method.</summary>
/// <param name="Id">The contribution id.</param>
/// <param name="Name">The display name.</param>
/// <param name="Function">The signing function.</param>
/// <param name="Fields">The fields the user fills in.</param>
public sealed record AuthMethodContribution(string Id, string Name, string Function, IReadOnlyList<PluginAuthField> Fields);

/// <summary>The kind of an authentication field.</summary>
public enum PluginFieldKind
{
    /// <summary>A single-line text.</summary>
    Text,

    /// <summary>A secret, stored in the vault.</summary>
    Secret,

    /// <summary>A multi-line text.</summary>
    Multiline,

    /// <summary>One value among <see cref="PluginAuthField.Choices"/>.</summary>
    Choice,
}

/// <summary>A field of a plugin authentication method.</summary>
/// <param name="Name">The key given to the plugin function.</param>
/// <param name="Label">The label shown to the user.</param>
/// <param name="Kind">The field kind.</param>
/// <param name="Default">The default value, empty when none.</param>
/// <param name="Choices">The allowed values of a choice field.</param>
public sealed record PluginAuthField(string Name, string Label, PluginFieldKind Kind, string Default, IReadOnlyList<string> Choices);

/// <summary>A script snippet.</summary>
/// <param name="Prefix">The completion prefix.</param>
/// <param name="Name">The display name.</param>
/// <param name="Phase"><c>any</c>, <c>preRequest</c> or <c>postResponse</c>.</param>
/// <param name="JavaScript">The JavaScript body, if any.</param>
/// <param name="Lua">The Lua body, if any.</param>
public sealed record SnippetContribution(string Prefix, string Name, string Phase, string? JavaScript, string? Lua);
