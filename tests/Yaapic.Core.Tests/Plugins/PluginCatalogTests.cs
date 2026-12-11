using System.Text;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Updates;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginCatalogTests
{
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private sealed class GatedFolders(InMemoryPluginFolderStore inner) : IPluginFolderStore
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int _calls;

        public bool HasWorkspace => inner.HasWorkspace;

        public async Task<IReadOnlyList<PluginFolder>> ListAsync(CancellationToken ct)
        {
            var snapshot = await inner.ListAsync(ct);
            if (Interlocked.Increment(ref _calls) == 1)
            {
                Entered.SetResult();
                await Release.Task;
            }

            return snapshot;
        }

        public Task InstallAsync(PluginLocation location, string pluginId, PluginPackage package, CancellationToken ct) =>
            inner.InstallAsync(location, pluginId, package, ct);

        public Task RemoveAsync(PluginLocation location, string pluginId, CancellationToken ct) => inner.RemoveAsync(location, pluginId, ct);

        public string PathOf(PluginLocation location, string pluginId) => inner.PathOf(location, pluginId);
    }

    private const string Id = "com.example.acme";

    private readonly InMemoryPluginFolderStore _folders = new();
    private readonly InMemoryPluginStateStore _state = new();
    private string? _workspace = "w1";

    private PluginCatalog Catalog(IPluginFolderStore? folders = null, string version = "0.6.0") =>
        new(folders ?? _folders, _state, new PluginManifestParser(new JsonYaml()), new AppInfo(AppVersion.Parse(version)), () => _workspace);

    private static string Manifest(string id = Id, string range = ">=0.1.0", string network = "", string entry = "main.js", string apiVersion = "1") =>
        $$"""
        { "apiVersion": {{apiVersion}}, "id": "{{id}}", "name": "N", "version": "1.0.0", "publisher": "P",
          "engines": { "yaapic": "{{range}}" },
          "runtime": { "language": "javascript", "entry": "{{entry}}" },
          "permissions": { "network": [{{network}}] },
          "contributes": { "codeGenerators": [{ "id": "httpie", "name": "HTTPie", "editorLanguage": "shell", "function": "generate" }] } }
        """;

    private static PluginPackage Package(string manifest, string script = "1") =>
        new([new PluginFile("plugin.yaml", Encoding.UTF8.GetBytes(manifest)), new PluginFile("main.js", Encoding.UTF8.GetBytes(script))]);

    private PluginFolder Add(PluginLocation location, string name, PluginPackage package)
    {
        var folder = new PluginFolder(location, name, _folders.PathOf(location, name), package, []);
        _folders.Folders.Add(folder);
        return folder;
    }

    private void Approve(PluginLocation location, PluginPackage package, bool enabled = true, string id = Id, params string[] hosts) =>
        _state.Approvals =
        [
            .. _state.Approvals,
            new PluginApproval(PluginStateKey.For(location, id, location == PluginLocation.Workspace ? _workspace : null), "1.0.0",
                PluginContentHash.Compute(package.Files), hosts, enabled, DateTimeOffset.UnixEpoch),
        ];

    private static async Task<PluginEntry> Single(PluginCatalog catalog)
    {
        await catalog.ReloadAsync(CancellationToken.None);
        return Assert.Single(catalog.Plugins);
    }

    [Fact]
    public async Task Approved_plugin_is_enabled()
    {
        var package = Package(Manifest());
        Add(PluginLocation.User, Id, package);
        Approve(PluginLocation.User, package);

        var catalog = Catalog();
        var entry = await Single(catalog);

        Assert.Equal(PluginState.Enabled, entry.State);
        Assert.Null(entry.Reason);
        Assert.Equal(Id, entry.Id);
        Assert.Equal($"user/{Id}", entry.StateKey);
        Assert.Same(entry, catalog.Find(Id));
    }

    [Fact]
    public async Task Approval_with_enabled_false_is_disabled()
    {
        var package = Package(Manifest());
        Add(PluginLocation.User, Id, package);
        Approve(PluginLocation.User, package, enabled: false);

        Assert.Equal(PluginState.Disabled, (await Single(Catalog())).State);
    }

    [Fact]
    public async Task Missing_approval_needs_review()
    {
        Add(PluginLocation.User, Id, Package(Manifest(network: "\"a.example.com\"")));

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.NeedsReview, entry.State);
        Assert.Equal("Not approved yet.", entry.Reason);
        Assert.Equal(["a.example.com"], entry.NewHosts);
    }

    [Fact]
    public async Task Changed_file_after_approval_needs_review()
    {
        var approved = Package(Manifest());
        Add(PluginLocation.User, Id, Package(Manifest(), script: "2"));
        Approve(PluginLocation.User, approved);

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.NeedsReview, entry.State);
        Assert.Equal("Changed since you approved it.", entry.Reason);
    }

    [Fact]
    public async Task New_declared_host_needs_review()
    {
        var package = Package(Manifest(network: "\"a.example.com\", \"b.example.com\""));
        Add(PluginLocation.User, Id, package);
        Approve(PluginLocation.User, package, true, Id, "a.example.com");

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.NeedsReview, entry.State);
        Assert.Equal("Asks for new network hosts.", entry.Reason);
        Assert.Equal(["b.example.com"], entry.NewHosts);
    }

    [Fact]
    public async Task Folder_problems_are_invalid()
    {
        _folders.Folders.Add(new PluginFolder(PluginLocation.User, "x", "/x", null, ["Too big."]));

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.Invalid, entry.State);
        Assert.Equal("Too big.", entry.Reason);
        Assert.Equal("x", entry.Id);
    }

    [Fact]
    public async Task Manifest_errors_are_invalid()
    {
        Add(PluginLocation.User, Id, Package("""{ "apiVersion": 1 }"""));

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.Invalid, entry.State);
        Assert.NotEmpty(entry.Problems);
        Assert.Equal(entry.Problems[0], entry.Reason);
    }

    [Fact]
    public async Task Folder_name_must_be_the_plugin_id()
    {
        Add(PluginLocation.User, "other", Package(Manifest()));

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.Invalid, entry.State);
        Assert.Equal($"The folder name must be the plugin id {Id}.", entry.Reason);
    }

    [Fact]
    public async Task Missing_entry_script_is_invalid()
    {
        Add(PluginLocation.User, Id, Package(Manifest(entry: "gone.js")));

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.Invalid, entry.State);
        Assert.Equal("The entry script gone.js is missing.", entry.Reason);
    }

    [Fact]
    public async Task Other_api_version_is_incompatible()
    {
        Add(PluginLocation.User, Id, Package(Manifest(apiVersion: "2")));

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.Incompatible, entry.State);
        Assert.False(string.IsNullOrEmpty(entry.Reason));
    }

    [Fact]
    public async Task Yaapic_range_excluding_the_app_is_incompatible()
    {
        Add(PluginLocation.User, Id, Package(Manifest(range: ">=1.0.0")));

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.Incompatible, entry.State);
        Assert.Equal("Needs Yaapic >=1.0.0; this is 0.6.0.", entry.Reason);
    }

    [Fact]
    public async Task Invalid_wins_over_unapproved()
    {
        Add(PluginLocation.User, Id, Package(Manifest(entry: "gone.js")));

        Assert.Equal(PluginState.Invalid, (await Single(Catalog())).State);
    }

    [Fact]
    public async Task User_copy_wins_over_workspace_copy()
    {
        var package = Package(Manifest());
        Add(PluginLocation.User, Id, package);
        Add(PluginLocation.Workspace, Id, package);
        Approve(PluginLocation.User, package);
        var catalog = Catalog();

        await catalog.ReloadAsync(CancellationToken.None);

        Assert.Equal(PluginState.Enabled, catalog.Plugins.Single(e => e.Location == PluginLocation.User).State);
        var workspace = catalog.Plugins.Single(e => e.Location == PluginLocation.Workspace);
        Assert.Equal(PluginState.Conflict, workspace.State);
        Assert.Equal("Also installed for you; your copy is used.", workspace.Reason);
        Assert.Equal(PluginLocation.User, catalog.Find(Id)!.Location);
    }

    [Fact]
    public async Task Workspace_plugin_needs_an_open_workspace()
    {
        Add(PluginLocation.Workspace, Id, Package(Manifest()));
        _workspace = null;

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.NeedsReview, entry.State);
        Assert.Equal("Open the workspace to approve its plugins.", entry.Reason);
    }

    [Fact]
    public async Task Workspace_plugin_is_approved_under_its_workspace_key()
    {
        var package = Package(Manifest());
        Add(PluginLocation.Workspace, Id, package);
        Approve(PluginLocation.Workspace, package);

        var entry = await Single(Catalog());

        Assert.Equal(PluginState.Enabled, entry.State);
        Assert.Equal($"workspace/w1/{Id}", entry.StateKey);
    }

    [Fact]
    public async Task Trusted_workspace_plugin_is_enabled_without_approval()
    {
        Add(PluginLocation.Workspace, Id, Package(Manifest(network: "\"a.example.com\"")));
        var catalog = Catalog();
        catalog.TrustWorkspace = true;

        var entry = await Single(catalog);

        Assert.Equal(PluginState.Enabled, entry.State);
        Assert.Empty(_state.Approvals);
    }

    [Fact]
    public async Task Changed_is_raised_once_per_reload()
    {
        var catalog = Catalog();
        var raised = 0;
        catalog.Changed += (_, _) => raised++;

        await catalog.ReloadAsync(CancellationToken.None);
        await catalog.ReloadAsync(CancellationToken.None);

        Assert.Equal(2, raised);
    }

    [Fact]
    public async Task Concurrent_reloads_end_with_the_latest_data()
    {
        var gated = new GatedFolders(_folders);
        var catalog = Catalog(gated);

        var first = catalog.ReloadAsync(CancellationToken.None);
        await gated.Entered.Task;
        var package = Package(Manifest());
        Add(PluginLocation.User, Id, package);
        var second = catalog.ReloadAsync(CancellationToken.None);
        gated.Release.SetResult();
        await Task.WhenAll(first, second);

        Assert.Single(catalog.Plugins);
    }
}
