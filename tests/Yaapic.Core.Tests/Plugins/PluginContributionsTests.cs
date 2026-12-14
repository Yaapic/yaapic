using System.Text;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Secrets;
using Yaapic.Core.Updates;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginContributionsTests
{
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private sealed class Sniffer(string id, ImportConfidence confidence, List<string> log) : IImporter
    {
        public string Id => id;

        public string DisplayName => id;

        public ImportConfidence Sniff(ImportInput input)
        {
            log.Add(id);
            return confidence;
        }

        public ImportBundle Import(ImportInput input, ImportContext context) => throw new NotSupportedException();
    }

    private const string Id = "com.example.acme";

    private readonly InMemoryPluginFolderStore _folders = new();
    private readonly InMemoryPluginStateStore _state = new();
    private readonly PluginCatalog _catalog;
    private readonly PluginContributions _contributions;
    private PluginPackage? _package;
    private int _changed;

    public PluginContributionsTests()
    {
        _catalog = new PluginCatalog(_folders, _state, new PluginManifestParser(new JsonYaml()), new AppInfo(AppVersion.Parse("0.6.0")), () => null);
        var runner = new PluginCallRunner(
            new FakePluginRuntime(),
            new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.Unknown, "x"))),
            new FixedSecretRedactor([]),
            new ManualTimeProvider(DateTimeOffset.UnixEpoch),
            (_, _) => { });
        _contributions = new PluginContributions(_catalog, runner);
        _contributions.Changed += (_, _) => _changed++;
    }

    private async Task SetAsync(bool enabled)
    {
        const string manifest = $$"""
            { "apiVersion": 1, "id": "{{Id}}", "name": "Acme", "version": "1.0.0", "publisher": "P",
              "engines": { "yaapic": ">=0.1.0" },
              "runtime": { "language": "javascript", "entry": "main.js" },
              "contributes": {
                "authMethods": [{ "id": "hmac", "name": "HMAC", "function": "sign", "fields": [] }],
                "snippets": [{ "prefix": "ab", "name": "A", "phase": "postResponse", "javascript": "a()" },
                             { "prefix": "cd", "name": "C", "phase": "postResponse", "lua": "c()" }] } }
            """;
        _package = new PluginPackage([
            new PluginFile("plugin.yaml", Encoding.UTF8.GetBytes(manifest)),
            new PluginFile("main.js", Encoding.UTF8.GetBytes("// source")),
        ]);
        _folders.Folders.Clear();
        _folders.Folders.Add(new PluginFolder(PluginLocation.User, Id, _folders.PathOf(PluginLocation.User, Id), _package, []));
        _state.Approvals = [new PluginApproval($"user/{Id}", "1.0.0", PluginContentHash.Compute(_package.Files), [], enabled, DateTimeOffset.UnixEpoch)];
        await _catalog.ReloadAsync(CancellationToken.None);
    }

    [Fact]
    public void Without_plugins_everything_is_empty()
    {
        Assert.Empty(_contributions.Snippets);
        Assert.Empty(_contributions.AuthMethods);
        Assert.Empty(_contributions.CodeGenerators);
        Assert.Null(_contributions.FindAuthMethod(Id, "hmac", out var plugin));
        Assert.Null(plugin);
    }

    [Fact]
    public async Task Enabling_fills_snippets_and_auth_methods_and_raises_Changed_once()
    {
        await SetAsync(true);

        Assert.Equal(1, _changed);
        Assert.Equal(["ab", "cd"], _contributions.Snippets.Select(s => s.Snippet.Prefix));
        Assert.All(_contributions.Snippets, s => Assert.Equal("Acme", s.PluginName));
        var choice = Assert.Single(_contributions.AuthMethods);
        Assert.Equal((Id, "Acme", "hmac"), (choice.PluginId, choice.PluginName, choice.Method.Id));
    }

    [Fact]
    public async Task Disabling_empties_the_lists_and_FindAuthMethod_only_sees_enabled_plugins()
    {
        await SetAsync(true);
        Assert.NotNull(_contributions.FindAuthMethod(Id, "hmac", out var plugin));
        Assert.Equal(Id, plugin!.Id);
        Assert.Null(_contributions.FindAuthMethod(Id, "nope", out _));

        await SetAsync(false);

        Assert.Equal(2, _changed);
        Assert.Empty(_contributions.Snippets);
        Assert.Empty(_contributions.AuthMethods);
        Assert.Null(_contributions.FindAuthMethod(Id, "hmac", out plugin));
        Assert.Null(plugin);
    }

    [Fact]
    public void Detect_skips_plugin_sniffs_when_a_built_in_is_certain()
    {
        var log = new List<string>();
        var plugins = new FakePluginContributions { Importers = [new Sniffer("plugin", ImportConfidence.Certain, log)] };
        var input = ImportInput.FromText("x", "x");

        var certain = new ImporterRegistry([new Sniffer("built", ImportConfidence.Certain, log)], plugins);
        Assert.Equal(["built"], certain.Detect(input).Select(i => i.Id));
        Assert.Equal(["built"], log);

        log.Clear();
        var possible = new ImporterRegistry([new Sniffer("built", ImportConfidence.Possible, log)], plugins);
        Assert.Equal(["plugin", "built"], possible.Detect(input).Select(i => i.Id));
        Assert.Equal(["built", "plugin"], log);
        Assert.Equal(["built", "plugin"], possible.Importers.Select(i => i.Id));
    }
}
