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
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions;
using Yaapic.UI.Abstractions.Plugins;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Plugins;

namespace Yaapic.ViewModels.Tests.Plugins;

public sealed class PluginsViewModelTests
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
        private readonly InMemoryPluginStateStore _inner = new();

        public bool Fail { get; set; }

        public Task<IReadOnlyList<PluginApproval>> LoadAsync(CancellationToken ct) => _inner.LoadAsync(ct);

        public Task SaveAsync(IReadOnlyList<PluginApproval> approvals, CancellationToken ct) =>
            Fail ? throw new StorageException("disk full") : _inner.SaveAsync(approvals, ct);
    }

    private sealed class Dialogs : IDialogService
    {
        public bool Consent { get; set; } = true;

        public bool Delete { get; set; } = true;

        public string? Pick { get; set; } = "p";

        public List<PluginConsentRequest> Requests { get; } = [];

        public List<(string Title, string Message)> Confirms { get; } = [];

        public Task<UnsavedChoice> ConfirmUnsavedAsync(string itemName) => Task.FromResult(UnsavedChoice.Cancel);

        public Task<bool> ConfirmDeleteAsync(string itemName) => Task.FromResult(Delete);

        public Task<bool> ConfirmAsync(string title, string message)
        {
            Confirms.Add((title, message));
            return Task.FromResult(true);
        }

        public Task<string?> PickFileAsync(string title) => Task.FromResult(Pick);

        public Task<bool> ConfirmPluginAsync(PluginConsentRequest request)
        {
            Requests.Add(request);
            return Task.FromResult(Consent);
        }
    }

    private const string Id = "com.example.acme";

    private readonly InMemoryPluginFolderStore _folders = new();
    private readonly FailingState _state = new();
    private readonly FakeReader _reader = new();
    private readonly Dialogs _dialogs = new();
    private readonly ConsoleViewModel _console = new();
    private readonly PluginCatalog _catalog;
    private readonly PluginsViewModel _vm;
    private bool _workspaceOpen = true;

    public PluginsViewModelTests()
    {
        Localizer.Use(UiLanguage.English);
        var parser = new PluginManifestParser(new JsonYaml());
        var app = new AppInfo(AppVersion.Parse("0.6.0"));
        _catalog = new PluginCatalog(_folders, _state, parser, app, () => _workspaceOpen ? "w1" : null);
        var manager = new PluginManager(_catalog, _folders, _state, _reader, parser, app, () => _workspaceOpen ? "w1" : null, TimeProvider.System);
        _vm = new PluginsViewModel(manager, _catalog, _dialogs, _console, () => _workspaceOpen);
    }

    private static PluginPackage Package(string version = "1.0.0", string network = "\"api.example.com\"", string range = ">=0.1.0")
    {
        var manifest = $$"""
            { "apiVersion": 1, "id": "{{Id}}", "name": "Acme", "version": "{{version}}", "publisher": "Acme Inc",
              "engines": { "yaapic": "{{range}}" },
              "runtime": { "language": "javascript", "entry": "main.js" },
              "permissions": { "network": [{{network}}] },
              "contributes": { "codeGenerators": [{ "id": "httpie", "name": "HTTPie", "editorLanguage": "shell", "function": "generate" }] } }
            """;
        return new PluginPackage([new PluginFile("plugin.yaml", Encoding.UTF8.GetBytes(manifest)), new PluginFile("main.js", Encoding.UTF8.GetBytes("1"))]);
    }

    private async Task InstallAsync(PluginPackage package, bool workspace = false)
    {
        _reader.Packages["p"] = package;
        await (workspace ? _vm.InstallForWorkspaceCommand.ExecuteAsync(null) : _vm.InstallCommand.ExecuteAsync(null));
    }

    [Fact]
    public async Task Load_lists_plugins_with_their_texts()
    {
        await InstallAsync(Package());
        _dialogs.Requests.Clear();
        await _vm.LoadAsync();
        var item = Assert.Single(_vm.Plugins);
        Assert.Equal("Acme", item.Name);
        Assert.Equal("1.0.0", item.Version);
        Assert.Equal("Acme Inc (not verified)", item.Publisher);
        Assert.Equal("For me", item.LocationText);
        Assert.Equal("Enabled", item.StateText);
        Assert.True(item.IsEnabled);
        Assert.True(item.CanToggle);
        Assert.False(item.CanApprove);
        Assert.Equal("Yaapic >=0.1.0", item.CompatibilityText);
        Assert.Equal("Code generator", Assert.Single(item.Contributions).Kind);
        Assert.Equal("api.example.com", Assert.Single(item.NetworkHosts).Text);
        Assert.False(_vm.IsEmpty);
    }

    [Fact]
    public async Task Empty_state()
    {
        await _vm.LoadAsync();
        Assert.True(_vm.IsEmpty);
        Assert.Contains("No plugins installed", _vm.EmptyText);
    }

    [Fact]
    public async Task Install_new_shows_consent_installs_selects_and_logs()
    {
        await InstallAsync(Package());
        var request = Assert.Single(_dialogs.Requests);
        Assert.Equal("Install Acme?", request.Title);
        Assert.Equal("Approve and enable", request.ConfirmText);
        Assert.Equal("Code generator: HTTPie", Assert.Single(request.Contributions).Text);
        Assert.Equal("api.example.com (new)", Assert.Single(request.NetworkHosts).Text);
        Assert.True(request.NetworkHosts[0].IsNew);
        Assert.Equal(Id, _vm.SelectedPlugin?.Id);
        Assert.Contains(_console.Lines, l => l.Message == "Plugin Acme 1.0.0 installed.");
    }

    [Fact]
    public async Task Install_canceled_changes_nothing()
    {
        _dialogs.Consent = false;
        await InstallAsync(Package());
        Assert.Empty(_vm.Plugins);
        Assert.Empty(_folders.Folders);
    }

    [Fact]
    public async Task Install_update_and_downgrade_titles()
    {
        await InstallAsync(Package("1.0.0"));
        await InstallAsync(Package("1.1.0"));
        await InstallAsync(Package("0.9.0"));
        await InstallAsync(Package("0.9.0"));
        Assert.Equal(
            ["Install Acme?", "Update Acme from 1.0.0 to 1.1.0?", "Downgrade Acme from 1.1.0 to 0.9.0?", "Reinstall Acme?"],
            _dialogs.Requests.Select(r => r.Title));
    }

    [Fact]
    public async Task Package_with_problems_is_not_installed()
    {
        await InstallAsync(Package(range: ">=9.0.0"));
        Assert.Empty(_dialogs.Requests);
        Assert.Empty(_folders.Folders);
        var confirm = Assert.Single(_dialogs.Confirms);
        Assert.Equal("Cannot install this plugin", confirm.Title);
        Assert.False(string.IsNullOrWhiteSpace(confirm.Message));
    }

    [Fact]
    public async Task Install_for_workspace_needs_a_workspace_and_warns_about_a_user_copy()
    {
        await InstallAsync(Package());
        Assert.True(_vm.InstallForWorkspaceCommand.CanExecute(null));
        _dialogs.Requests.Clear();
        await InstallAsync(Package(), workspace: true);
        Assert.Contains(Strings.PluginManagerAlsoUser, Assert.Single(_dialogs.Requests).Warning);

        _workspaceOpen = false;
        _vm.NotifyWorkspaceChanged();
        Assert.False(_vm.InstallForWorkspaceCommand.CanExecute(null));
    }

    [Fact]
    public async Task Approve_flags_new_hosts()
    {
        await InstallAsync(Package());
        await InstallAsync(Package("1.1.0", "\"api.example.com\", \"b.example.com\""));
        _dialogs.Requests.Clear();
        _dialogs.Consent = false;
        await InstallAsync(Package("1.1.0", "\"api.example.com\", \"b.example.com\""));
        _dialogs.Consent = true;

        // Replace the folder content behind the catalog's back so the plugin needs review.
        _folders.Folders[0] = _folders.Folders[0] with { Package = Package("1.2.0", "\"api.example.com\", \"c.example.com\"") };
        await _vm.ReloadCommand.ExecuteAsync(null);
        var item = Assert.Single(_vm.Plugins);
        Assert.True(item.CanApprove);
        Assert.Equal("Needs review", item.StateText);
        _dialogs.Requests.Clear();
        await item.ApproveCommand.ExecuteAsync(null);
        var request = Assert.Single(_dialogs.Requests);
        Assert.Equal("Approve Acme?", request.Title);
        Assert.Contains(request.NetworkHosts, h => h.IsNew && h.Text == "c.example.com (new)");
        Assert.Contains(request.NetworkHosts, h => !h.IsNew && h.Text == "api.example.com");
        Assert.Equal(PluginState.Enabled, _vm.Plugins[0].State);
    }

    [Fact]
    public async Task Toggle_saves_and_reverts_on_failure()
    {
        await InstallAsync(Package());
        _vm.SelectedPlugin!.IsEnabled = false;
        await _vm.SelectedPlugin.PendingToggle;
        Assert.Equal(PluginState.Disabled, _vm.SelectedPlugin.State);
        Assert.False(_vm.SelectedPlugin.IsEnabled);

        _state.Fail = true;
        var item = _vm.SelectedPlugin;
        item.IsEnabled = true;
        await item.PendingToggle;
        Assert.False(item.IsEnabled);
        Assert.Equal(PluginState.Disabled, item.State);
        Assert.Contains(_console.Lines, l => l.IsError && l.Message == "disk full");
    }

    [Fact]
    public async Task Remove_for_me_and_for_the_workspace()
    {
        await InstallAsync(Package());
        await _vm.SelectedPlugin!.RemoveCommand.ExecuteAsync(null);
        Assert.Empty(_vm.Plugins);
        Assert.Empty(_dialogs.Confirms);

        await InstallAsync(Package(), workspace: true);
        await _vm.SelectedPlugin!.RemoveCommand.ExecuteAsync(null);
        Assert.Empty(_vm.Plugins);
        Assert.Equal(Strings.PluginRemoveWorkspace, Assert.Single(_dialogs.Confirms).Message);
    }

    [Fact]
    public async Task Remove_canceled_keeps_the_plugin()
    {
        await InstallAsync(Package());
        _dialogs.Delete = false;
        await _vm.SelectedPlugin!.RemoveCommand.ExecuteAsync(null);
        Assert.Single(_vm.Plugins);
    }

    [Fact]
    public async Task Selection_is_kept_across_reload()
    {
        await InstallAsync(Package());
        var other = Package().Files.Select(f => f.Path == "plugin.yaml"
            ? new PluginFile(f.Path, Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(f.Content.Span).Replace(Id, "com.example.zeta")))
            : f);
        _folders.Folders.Add(new PluginFolder(PluginLocation.User, "com.example.zeta", "/z", new PluginPackage([.. other]), []));
        await _vm.ReloadCommand.ExecuteAsync(null);
        _vm.SelectedPlugin = _vm.Plugins.First(p => p.Id == "com.example.zeta");
        await _vm.ReloadCommand.ExecuteAsync(null);
        Assert.Equal("com.example.zeta", _vm.SelectedPlugin?.Id);
    }

    [Fact]
    public async Task Manager_errors_go_to_the_console()
    {
        _state.Fail = true;
        await InstallAsync(Package());
        Assert.Contains(_console.Lines, l => l.IsError);
    }

    [Fact]
    public async Task Default_consent_falls_back_to_confirm()
    {
        var fake = new FakeDialogService { ConfirmAnswer = false };
        var request = new PluginConsentRequest("T", "N", "1", "P", "L", [], [new PluginConsentLine("h", false)], "W", "OK");
        Assert.False(await ((IDialogService)fake).ConfirmPluginAsync(request));
        Assert.Contains("W", Assert.Single(fake.ConfirmMessages));
        Assert.Contains("h", fake.ConfirmMessages[0]);
    }
}
