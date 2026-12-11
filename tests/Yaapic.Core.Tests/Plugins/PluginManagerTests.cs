using System.Text;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Storage;
using Yaapic.Core.Updates;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginManagerTests
{
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private sealed class FakeReader : IPluginPackageReader
    {
        public Dictionary<string, PluginPackage> Packages { get; } = [];

        public Task<PluginPackage> ReadAsync(string path, CancellationToken ct) =>
            Packages.TryGetValue(path, out var p) ? Task.FromResult(p) : throw new PluginPackageException("bad package");
    }

    private sealed class FailingState : IPluginStateStore
    {
        public Task<IReadOnlyList<PluginApproval>> LoadAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PluginApproval>>([]);

        public Task SaveAsync(IReadOnlyList<PluginApproval> approvals, CancellationToken ct) => throw new StorageException("disk full");
    }

    private const string Id = "com.example.acme";

    private readonly InMemoryPluginFolderStore _folders = new();
    private readonly InMemoryPluginStateStore _state = new();
    private readonly FakeReader _reader = new();
    private string? _workspace = "w1";

    private PluginManager Manager(IPluginStateStore? state = null)
    {
        var parser = new PluginManifestParser(new JsonYaml());
        var app = new AppInfo(AppVersion.Parse("0.6.0"));
        var store = state ?? _state;
        var catalog = new PluginCatalog(_folders, store, parser, app, () => _workspace);
        Catalog = catalog;
        return new PluginManager(catalog, _folders, store, _reader, parser, app, () => _workspace, TimeProvider.System);
    }

    private PluginCatalog Catalog { get; set; } = null!;

    private static PluginPackage Package(string version = "1.0.0", string range = ">=0.1.0", string network = "\"api.example.com\"", string entry = "main.js", bool withEntry = true)
    {
        var manifest = $$"""
            { "apiVersion": 1, "id": "{{Id}}", "name": "N", "version": "{{version}}", "publisher": "P",
              "engines": { "yaapic": "{{range}}" },
              "runtime": { "language": "javascript", "entry": "{{entry}}" },
              "permissions": { "network": [{{network}}] },
              "contributes": { "codeGenerators": [{ "id": "httpie", "name": "HTTPie", "editorLanguage": "shell", "function": "generate" }] } }
            """;
        List<PluginFile> files = [new("plugin.yaml", Encoding.UTF8.GetBytes(manifest))];
        if (withEntry)
        {
            files.Add(new PluginFile("main.js", Encoding.UTF8.GetBytes("1")));
        }

        return new PluginPackage(files);
    }

    private async Task<PluginInstallPlan> Plan(PluginManager m, PluginPackage package, PluginLocation target = PluginLocation.User)
    {
        _reader.Packages["p"] = package;
        return await m.PrepareInstallAsync("p", target, CancellationToken.None);
    }

    private async Task<PluginEntry> Install(PluginManager m, PluginPackage package, PluginLocation target = PluginLocation.User)
    {
        await m.InstallAsync(await Plan(m, package, target), CancellationToken.None);
        return Catalog.Plugins.First(e => e.Location == target);
    }

    [Fact]
    public async Task Plan_kinds()
    {
        var m = Manager();
        var plan = await Plan(m, Package());
        Assert.True(plan.CanInstall);
        Assert.Equal(PluginInstallKind.New, plan.Kind);
        Assert.Equal(["api.example.com"], plan.NewHosts);

        await Install(m, Package("1.0.0"));
        Assert.Equal(PluginInstallKind.Reinstall, (await Plan(m, Package("1.0.0"))).Kind);
        var update = await Plan(m, Package("1.1.0", network: "\"api.example.com\", \"b.example.com\""));
        Assert.Equal(PluginInstallKind.Update, update.Kind);
        Assert.Equal(AppVersion.Parse("1.0.0"), update.PreviousVersion);
        Assert.Equal(["b.example.com"], update.NewHosts);
        Assert.Equal(PluginInstallKind.Downgrade, (await Plan(m, Package("0.9.0"))).Kind);
    }

    [Fact]
    public async Task Plan_problems()
    {
        var m = Manager();
        Assert.False((await m.PrepareInstallAsync("missing", PluginLocation.User, CancellationToken.None)).CanInstall);
        Assert.False((await Plan(m, Package(range: ">=9.0.0"))).CanInstall);
        Assert.False((await Plan(m, Package(withEntry: false))).CanInstall);
        Assert.False((await Plan(m, new PluginPackage([new PluginFile("main.js", new byte[1])]))).CanInstall);
        _workspace = null;
        Assert.False((await Plan(m, Package(), PluginLocation.Workspace)).CanInstall);
    }

    [Fact]
    public async Task Workspace_install_warns_when_user_copy_exists()
    {
        var m = Manager();
        await Install(m, Package());
        var plan = await Plan(m, Package(), PluginLocation.Workspace);
        Assert.True(plan.CanInstall);
        Assert.Single(plan.Warnings);
    }

    [Fact]
    public async Task Install_writes_folder_and_approval()
    {
        var m = Manager();
        var entry = await Install(m, Package());
        Assert.Equal(PluginState.Enabled, entry.State);
        Assert.Single(_folders.Folders);
        var approval = Assert.Single(_state.Approvals);
        Assert.Equal("user/" + Id, approval.Key);
        Assert.Equal(["api.example.com"], approval.GrantedNetwork);
    }

    [Fact]
    public async Task Install_with_problems_throws()
    {
        var m = Manager();
        var plan = await Plan(m, Package(range: ">=9.0.0"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.InstallAsync(plan, CancellationToken.None));
    }

    [Fact]
    public async Task State_failure_leaves_needs_review()
    {
        var m = Manager(new FailingState());
        var plan = await Plan(m, Package());
        await Assert.ThrowsAsync<StorageException>(() => m.InstallAsync(plan, CancellationToken.None));
        Assert.Equal(PluginState.NeedsReview, Assert.Single(Catalog.Plugins).State);
    }

    [Fact]
    public async Task Approve_enable_disable_remove()
    {
        var m = Manager();
        await Install(m, Package());
        await m.SetEnabledAsync(Catalog.Plugins[0], false, CancellationToken.None);
        Assert.Equal(PluginState.Disabled, Catalog.Plugins[0].State);
        await m.SetEnabledAsync(Catalog.Plugins[0], true, CancellationToken.None);
        Assert.Equal(PluginState.Enabled, Catalog.Plugins[0].State);

        // Changed files need a new review, then approval.
        _folders.Folders[0] = _folders.Folders[0] with { Package = Package("1.0.1") };
        await m.ReloadAsync(CancellationToken.None);
        Assert.Equal(PluginState.NeedsReview, Catalog.Plugins[0].State);
        await m.ApproveAsync(Catalog.Plugins[0], CancellationToken.None);
        Assert.Equal(PluginState.Enabled, Catalog.Plugins[0].State);

        await m.RemoveAsync(Catalog.Plugins[0], CancellationToken.None);
        Assert.Empty(_folders.Folders);
        Assert.Empty(_state.Approvals);
        Assert.Empty(Catalog.Plugins);
    }

    [Fact]
    public async Task Approve_on_other_state_throws_and_other_approvals_survive()
    {
        var other = new PluginApproval("user/other", "1.0.0", "h", [], true, DateTimeOffset.UnixEpoch);
        _state.Approvals = [other];
        var m = Manager();
        var entry = await Install(m, Package());
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.ApproveAsync(entry, CancellationToken.None));
        await m.SetEnabledAsync(entry, false, CancellationToken.None);
        Assert.Contains(other, _state.Approvals);
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.SetEnabledAsync(entry with { State = PluginState.NeedsReview }, true, CancellationToken.None));
    }
}
