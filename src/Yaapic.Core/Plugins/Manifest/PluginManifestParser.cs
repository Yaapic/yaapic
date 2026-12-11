using System.Text;
using System.Text.RegularExpressions;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Permissions;
using Yaapic.Core.Updates;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Manifest;

/// <summary>The outcome of reading a <c>plugin.yaml</c>.</summary>
/// <param name="Manifest">The manifest, or <see langword="null"/> when <paramref name="Errors"/> is not empty.</param>
/// <param name="Errors">Every problem found.</param>
/// <param name="Warnings">Non-blocking remarks, such as unknown keys.</param>
/// <param name="IsIncompatible">Whether the plugin needs another plugin API version (the message is in <paramref name="Errors"/>).</param>
public sealed record PluginManifestResult(
    PluginManifest? Manifest,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    bool IsIncompatible);

/// <summary>Reads <c>plugin.yaml</c> text into a <see cref="PluginManifest"/> and reports every problem.</summary>
/// <param name="yaml">The YAML reader.</param>
public sealed partial class PluginManifestParser(IYamlTreeReader yaml)
{
    private const int MaxBytes = 64 * 1024;
    private const int MaxPerKind = 20;
    private const int MaxSnippets = 100;

    private static readonly string[] RootKeys =
        ["apiVersion", "id", "name", "version", "publisher", "description", "homepage", "license", "engines", "runtime", "permissions", "contributes"];

    private readonly IYamlTreeReader _yaml = yaml ?? throw new ArgumentNullException(nameof(yaml));

    /// <summary>Parses a manifest.</summary>
    /// <param name="text">The <c>plugin.yaml</c> text.</param>
    /// <returns>The manifest and every error and warning; never throws for content.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public PluginManifestResult Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Encoding.UTF8.GetByteCount(text) > MaxBytes)
        {
            return new PluginManifestResult(null, [Strings.PluginManifestTooLarge], [], false);
        }

        DataNode root;
        try
        {
            root = _yaml.Parse(text);
        }
        catch (FormatException ex)
        {
            return new PluginManifestResult(null, [Strings.PluginManifestYaml(ex.Message)], [], false);
        }

        var run = new Run();
        if (!root.IsObject)
        {
            run.Errors.Add(Strings.PluginManifestNotObject("plugin.yaml"));
            return run.Result(null);
        }

        var api = root["apiVersion"];
        if (api is null || api.IsNull)
        {
            run.Errors.Add(Strings.PluginManifestMissing("apiVersion"));
        }
        else if (api.AsString() != "1")
        {
            return new PluginManifestResult(null, [Strings.PluginManifestIncompatible(api.AsString() ?? "?")], [], true);
        }

        run.Unknown(root, "", RootKeys);
        var id = run.Text(root, "id", "id", true);
        if (id is not null && (id.Length is < 3 or > 100 || !PluginIdPattern().IsMatch(id)))
        {
            run.Errors.Add(Strings.PluginManifestId("id"));
        }

        var name = run.Text(root, "name", "name", true);
        run.Length(name, "name", 1, 60);
        var versionText = run.Text(root, "version", "version", true);
        AppVersion? version = null;
        if (versionText is not null && !AppVersion.TryParse(versionText, out version))
        {
            run.Errors.Add(Strings.PluginManifestVersion("version", versionText));
        }

        var publisher = run.Text(root, "publisher", "publisher", true);
        var description = run.Text(root, "description", "description", false);
        run.Length(description, "description", 0, 300);
        var homepage = run.Text(root, "homepage", "homepage", false);
        if (homepage is not null && !(Uri.TryCreate(homepage, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
        {
            run.Errors.Add(Strings.PluginManifestHomepage("homepage"));
        }

        var license = run.Text(root, "license", "license", false);
        run.Length(license, "license", 0, 60);

        var range = ReadRange(run, root);
        var contributes = ReadContributes(run, root["contributes"]);
        var runtime = ReadRuntime(run, root["runtime"], contributes.HasScripted);
        var network = ReadNetwork(run, root["permissions"]);

        if (run.Errors.Count > 0)
        {
            return run.Result(null);
        }

        return run.Result(new PluginManifest(
            1, id!, name!, version!, publisher!, description ?? "", homepage, license, range!, runtime, network, contributes));
    }

    private static VersionRange? ReadRange(Run run, DataNode root)
    {
        var engines = root["engines"];
        if (engines is not null && !engines.IsNull && !engines.IsObject)
        {
            run.Errors.Add(Strings.PluginManifestNotObject("engines"));
            return null;
        }

        if (engines is null || engines.IsNull)
        {
            run.Errors.Add(Strings.PluginManifestMissing("engines.yaapic"));
            return null;
        }

        run.Unknown(engines, "engines", ["yaapic"]);
        var text = run.Text(engines, "yaapic", "engines.yaapic", true);
        if (text is null)
        {
            return null;
        }

        if (VersionRange.TryParse(text, out var range, out var error))
        {
            return range;
        }

        run.Errors.Add(Strings.PluginManifestRange("engines.yaapic", error!));
        return null;
    }

    private static PluginRuntimeSpec? ReadRuntime(Run run, DataNode? node, bool needed)
    {
        if (node is null || node.IsNull)
        {
            if (needed)
            {
                run.Errors.Add(Strings.PluginManifestRuntimeRequired);
            }

            return null;
        }

        if (!node.IsObject)
        {
            run.Errors.Add(Strings.PluginManifestNotObject("runtime"));
            return null;
        }

        if (!needed)
        {
            run.Errors.Add(Strings.PluginManifestRuntimeForbidden);
        }

        run.Unknown(node, "runtime", ["language", "entry", "kind"]);
        if (run.Text(node, "kind", "runtime.kind", false) is { } kind && kind == "process")
        {
            run.Errors.Add(Strings.PluginManifestProcess);
            return null;
        }

        var languageText = run.Text(node, "language", "runtime.language", true);
        var entry = run.Text(node, "entry", "runtime.entry", true);
        ScriptLanguage? language = languageText switch
        {
            "javascript" => ScriptLanguage.JavaScript,
            "lua" => ScriptLanguage.Lua,
            _ => null,
        };
        if (languageText is not null && language is null)
        {
            run.Errors.Add(Strings.PluginManifestLanguage("runtime.language"));
        }

        if (entry is null || language is null)
        {
            return null;
        }

        var extension = language == ScriptLanguage.Lua ? ".lua" : ".js";
        var parts = entry.Split('/', '\\');
        if (!entry.EndsWith(extension, StringComparison.Ordinal) || Path.IsPathRooted(entry) || entry.Contains(':', StringComparison.Ordinal)
            || parts.Any(p => p is "" or "." or ".."))
        {
            run.Errors.Add(Strings.PluginManifestEntry("runtime.entry", extension));
            return null;
        }

        return new PluginRuntimeSpec(language.Value, entry);
    }

    private static List<HostPattern> ReadNetwork(Run run, DataNode? permissions)
    {
        var result = new List<HostPattern>();
        if (permissions is null || permissions.IsNull)
        {
            return result;
        }

        if (!permissions.IsObject)
        {
            run.Errors.Add(Strings.PluginManifestNotObject("permissions"));
            return result;
        }

        foreach (var (key, _) in permissions.Members.Where(m => m.Key != "network"))
        {
            run.Errors.Add(Strings.PluginManifestUnknownPermission(key));
        }

        foreach (var item in run.Items(permissions["network"], "permissions.network", MaxPerKind))
        {
            if (HostPattern.TryParse(item.AsString(), out var pattern, out var error))
            {
                result.Add(pattern!);
            }
            else
            {
                run.Errors.Add(error!);
            }
        }

        return result;
    }

    private static ManifestContributions ReadContributes(Run run, DataNode? node)
    {
        if (node is not null && !node.IsNull && !node.IsObject)
        {
            run.Errors.Add(Strings.PluginManifestNotObject("contributes"));
            node = null;
        }

        node ??= DataNode.Object([]);
        run.Unknown(node, "contributes", ["codeGenerators", "importers", "exporters", "authMethods", "snippets"]);

        var generators = run.Each(node, "codeGenerators", MaxPerKind, ["id", "name", "editorLanguage", "function"], (item, path, ids) =>
            new CodeGeneratorContribution(
                run.ContributionId(item, path, ids),
                run.Text(item, "name", path + ".name", true) ?? "",
                run.Text(item, "editorLanguage", path + ".editorLanguage", true) ?? "",
                run.Function(item, "function", path, true)!));
        var importers = run.Each(node, "importers", MaxPerKind, ["id", "name", "sniff", "function"], (item, path, ids) =>
            new ImporterContribution(
                run.ContributionId(item, path, ids),
                run.Text(item, "name", path + ".name", true) ?? "",
                run.Function(item, "sniff", path, false),
                run.Function(item, "function", path, true)!));
        var exporters = run.Each(node, "exporters", MaxPerKind, ["id", "name", "fileExtension", "requiresCollection", "function"], (item, path, ids) =>
        {
            var extension = run.Text(item, "fileExtension", path + ".fileExtension", true) ?? "";
            if (extension.Length > 0 && !extension.StartsWith('.'))
            {
                run.Errors.Add(Strings.PluginManifestExtension(path + ".fileExtension"));
            }

            return new ExporterContribution(
                run.ContributionId(item, path, ids),
                run.Text(item, "name", path + ".name", true) ?? "",
                extension,
                run.Bool(item, "requiresCollection", path + ".requiresCollection"),
                run.Function(item, "function", path, true)!);
        });
        var auth = run.Each(node, "authMethods", MaxPerKind, ["id", "name", "function", "fields"], (item, path, ids) =>
            new AuthMethodContribution(
                run.ContributionId(item, path, ids),
                run.Text(item, "name", path + ".name", true) ?? "",
                run.Function(item, "function", path, true)!,
                ReadFields(run, item["fields"], path + ".fields")));
        var snippets = run.Each(node, "snippets", MaxSnippets, ["prefix", "name", "phase", "javascript", "lua"], (item, path, _) =>
            ReadSnippet(run, item, path), unique: false);

        return new ManifestContributions(generators, importers, exporters, auth, snippets);
    }

    private static List<PluginAuthField> ReadFields(Run run, DataNode? node, string path)
    {
        var fields = new List<PluginAuthField>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var item in run.Items(node, path, MaxPerKind))
        {
            var p = $"{path}[{index++}]";
            if (!item.IsObject)
            {
                run.Errors.Add(Strings.PluginManifestNotObject(p));
                continue;
            }

            run.Unknown(item, p, ["name", "label", "kind", "choices", "default"]);
            var name = run.Text(item, "name", p + ".name", true);
            if (name is not null && (!FieldNamePattern().IsMatch(name) || !names.Add(name)))
            {
                run.Errors.Add(Strings.PluginManifestFieldName(p + ".name"));
            }

            var label = run.Text(item, "label", p + ".label", true);
            var kindText = run.Text(item, "kind", p + ".kind", false) ?? "text";
            PluginFieldKind? kind = kindText switch
            {
                "text" => PluginFieldKind.Text,
                "secret" => PluginFieldKind.Secret,
                "multiline" => PluginFieldKind.Multiline,
                "choice" => PluginFieldKind.Choice,
                _ => null,
            };
            if (kind is null)
            {
                run.Errors.Add(Strings.PluginManifestFieldKind(p + ".kind"));
            }

            var choices = run.Items(item["choices"], p + ".choices", int.MaxValue).Select(c => c.AsString() ?? "").ToList();
            var def = run.Text(item, "default", p + ".default", false) ?? "";
            if (kind == PluginFieldKind.Choice)
            {
                if (choices.Count is < 1 or > 20)
                {
                    run.Errors.Add(Strings.PluginManifestChoices(p + ".choices"));
                }
                else if (def.Length > 0 && !choices.Contains(def))
                {
                    run.Errors.Add(Strings.PluginManifestChoiceDefault(p + ".default"));
                }
            }

            fields.Add(new PluginAuthField(name ?? "", label ?? "", kind ?? PluginFieldKind.Text, def, choices));
        }

        return fields;
    }

    private static SnippetContribution ReadSnippet(Run run, DataNode item, string path)
    {
        var prefix = run.Text(item, "prefix", path + ".prefix", true);
        if (prefix is not null && !SnippetPrefixPattern().IsMatch(prefix))
        {
            run.Errors.Add(Strings.PluginManifestPrefix(path + ".prefix"));
        }

        var name = run.Text(item, "name", path + ".name", true);
        var phase = run.Text(item, "phase", path + ".phase", false) ?? "any";
        if (phase is not ("any" or "preRequest" or "postResponse"))
        {
            run.Errors.Add(Strings.PluginManifestPhase(path + ".phase"));
        }

        var js = run.Text(item, "javascript", path + ".javascript", false);
        var lua = run.Text(item, "lua", path + ".lua", false);
        if (string.IsNullOrWhiteSpace(js) && string.IsNullOrWhiteSpace(lua))
        {
            run.Errors.Add(Strings.PluginManifestSnippetCode(path));
        }

        return new SnippetContribution(prefix ?? "", name ?? "", phase, js, lua);
    }

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*(\.[a-z0-9]+(-[a-z0-9]+)*)+$")]
    private static partial Regex PluginIdPattern();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]{0,39}$")]
    private static partial Regex ContributionIdPattern();

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]{0,63}$")]
    private static partial Regex FunctionPattern();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]{0,39}$")]
    private static partial Regex FieldNamePattern();

    [GeneratedRegex(@"^[a-z][a-z0-9]{1,29}$")]
    private static partial Regex SnippetPrefixPattern();

    /// <summary>Collects errors and warnings and offers the small readers shared by every section.</summary>
    private sealed class Run
    {
        public List<string> Errors { get; } = [];

        public List<string> Warnings { get; } = [];

        public PluginManifestResult Result(PluginManifest? manifest) => new(manifest, Errors, Warnings, false);

        public void Unknown(DataNode node, string path, string[] known)
        {
            foreach (var (key, _) in node.Members.Where(m => !known.Contains(m.Key)))
            {
                Warnings.Add(Strings.PluginManifestUnknownKey(path.Length == 0 ? key : path + "." + key));
            }
        }

        public void Length(string? value, string path, int min, int max)
        {
            if (value is not null && (value.Length < min || value.Length > max))
            {
                Errors.Add(Strings.PluginManifestLength(path, min, max));
            }
        }

        public string? Text(DataNode node, string key, string path, bool required)
        {
            var value = node[key];
            if (value is null || value.IsNull)
            {
                if (required)
                {
                    Errors.Add(Strings.PluginManifestMissing(path));
                }

                return null;
            }

            var text = value.AsString();
            if (text is null)
            {
                Errors.Add(Strings.PluginManifestNotText(path));
                return null;
            }

            if (required && text.Length == 0)
            {
                Errors.Add(Strings.PluginManifestMissing(path));
                return null;
            }

            return text;
        }

        public bool Bool(DataNode node, string key, string path)
        {
            var value = node[key];
            if (value is null || value.IsNull)
            {
                return false;
            }

            if (value.AsBool() is { } b)
            {
                return b;
            }

            Errors.Add(Strings.PluginManifestNotBool(path));
            return false;
        }

        public string? Function(DataNode node, string key, string path, bool required)
        {
            var text = Text(node, key, path + "." + key, required);
            if (text is not null && !FunctionPattern().IsMatch(text))
            {
                Errors.Add(Strings.PluginManifestFunction(path + "." + key));
            }

            return required ? text ?? "" : text;
        }

        public string ContributionId(DataNode node, string path, HashSet<string> ids)
        {
            var id = Text(node, "id", path + ".id", true);
            if (id is null)
            {
                return "";
            }

            if (!ContributionIdPattern().IsMatch(id))
            {
                Errors.Add(Strings.PluginManifestContributionId(path + ".id"));
            }
            else if (!ids.Add(id))
            {
                Errors.Add(Strings.PluginManifestDuplicate(path + ".id", id));
            }

            return id;
        }

        /// <summary>Returns the items of a list node, reporting a wrong type or too many entries.</summary>
        public IEnumerable<DataNode> Items(DataNode? node, string path, int max)
        {
            if (node is null || node.IsNull)
            {
                return [];
            }

            if (!node.IsArray)
            {
                Errors.Add(Strings.PluginManifestNotList(path));
                return [];
            }

            if (node.Items.Count > max)
            {
                Errors.Add(Strings.PluginManifestTooMany(path, max));
                return node.Items.Take(max);
            }

            return node.Items;
        }

        public List<T> Each<T>(DataNode parent, string key, int max, string[] known, Func<DataNode, string, HashSet<string>, T> read, bool unique = true)
        {
            var result = new List<T>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var index = 0;
            foreach (var item in Items(parent[key], "contributes." + key, max))
            {
                var path = $"contributes.{key}[{index++}]";
                if (!item.IsObject)
                {
                    Errors.Add(Strings.PluginManifestNotObject(path));
                    continue;
                }

                Unknown(item, path, known);
                result.Add(read(item, path, unique ? ids : []));
            }

            return result;
        }
    }
}
