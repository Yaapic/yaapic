using System.Text;
using Yaapic.Composition;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Plugins;
using Yaapic.Infrastructure.Secrets;
using Yaapic.Infrastructure.Storage;
using Yaapic.Infrastructure.Tests.EndToEnd;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Shell;

namespace Yaapic.Infrastructure.Tests.Composition;

public sealed class M9CompositionTests : IDisposable
{
    private const string Manifest = """
        { "apiVersion": 1, "id": "com.example.acme", "name": "Acme", "version": "1.0.0", "publisher": "P",
          "engines": { "yaapic": ">=0.0.0-0" },
          "runtime": { "language": "javascript", "entry": "main.js" },
          "contributes": {
            "codeGenerators": [{ "id": "httpie", "name": "HTTPie", "editorLanguage": "shell", "function": "generate" }],
            "authMethods": [{ "id": "hmac", "name": "HMAC", "function": "sign", "fields": [{ "name": "key", "label": "Key", "kind": "secret" }] }] } }
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-" + Guid.NewGuid().ToString("N"));
    private readonly string _data = Path.Combine(Path.GetTempPath(), "yaapic-data-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        TempWorkspace.Delete(_root);
        TempWorkspace.Delete(_data);
    }

    private async Task WritePluginsAsync()
    {
        var folder = Path.Combine(_data, "Yaapic", "plugins");
        var good = Path.Combine(folder, "com.example.acme");
        Directory.CreateDirectory(good);
        await File.WriteAllTextAsync(Path.Combine(good, "plugin.yaml"), Manifest, Ct);
        await File.WriteAllTextAsync(Path.Combine(good, "main.js"), "1", Ct);
        var broken = Path.Combine(folder, "broken");
        Directory.CreateDirectory(broken);
        await File.WriteAllTextAsync(Path.Combine(broken, "plugin.yaml"), "{ not a manifest", Ct);

        var hash = PluginContentHash.Compute(
        [
            new PluginFile("plugin.yaml", Encoding.UTF8.GetBytes(Manifest)),
            new PluginFile("main.js", Encoding.UTF8.GetBytes("1")),
        ]);
        await new FilePluginStateStore(_data).SaveAsync(
            [new PluginApproval(PluginStateKey.For(PluginLocation.User, "com.example.acme", null), "1.0.0", hash, [], true, DateTimeOffset.UnixEpoch)], Ct);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnApprovedPluginContributesAndABrokenOneDoesNotStopTheStartUp()
    {
        await WritePluginsAsync();
        var plugins = PluginStack.Create(
            _root, _data, new FakeHttpTransport((_, _) => throw new NotSupportedException()), new FixedSecretRedactor([]), TimeProvider.System, AppComposition.CreateAppInfo(), (_, _) => { });

        await plugins.Catalog.ReloadAsync(Ct);

        Assert.True(plugins.Catalog.Find("com.example.acme")?.State == PluginState.Enabled, string.Join("|", plugins.Catalog.Plugins.Select(p => p.State + ":" + string.Join(",", p.Problems))));
        Assert.Contains(plugins.Contributions.CodeGenerators, g => g.Id.Contains("httpie", StringComparison.Ordinal));
        Assert.Contains(plugins.Contributions.AuthMethods, a => a.PluginId == "com.example.acme" && a.Method.Id == "hmac");
        Assert.Equal(PluginState.Enabled, plugins.Catalog.Find("com.example.acme")!.State);
        Assert.Equal(2, plugins.Catalog.Plugins.Count);
    }

    [Fact]
    public async Task TheShellCarriesThePluginsSectionAndLoadsTheCatalogInTheBackground()
    {
        await WritePluginsAsync();
        var shell = AppComposition.CreateShell(_root, new FakeDialogService(), null, new DefaultVaultLocation(_data), [], userDataDirectory: _data);
        await shell.InitializeAsync();

        Assert.NotNull(shell.Plugins);
        Assert.True(shell.ShowPluginsCommand.CanExecute(null));
        for (var i = 0; i < 200 && shell.Plugins.Plugins.Count < 2; i++)
        {
            await Task.Delay(50, Ct);
        }

        Assert.Equal(2, shell.Plugins.Plugins.Count);
        Assert.Contains(shell.Plugins.Plugins, p => p.State == PluginState.Invalid);
        Assert.Contains(shell.Plugins.Plugins, p => p.State == PluginState.Enabled);
        shell.Palette.OpenCommand.Execute(null);
        Assert.Contains(shell.Palette.Results, r => r.Item.Id == "command:plugins");
        Assert.Contains(shell.Palette.Results, r => r.Item.Id == "command:plugins-install");
    }
}
