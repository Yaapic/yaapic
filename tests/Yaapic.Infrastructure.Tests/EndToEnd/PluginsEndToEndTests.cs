using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Yaapic.Composition;
using Yaapic.Core.Http;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Runner;
using Yaapic.Core.Plugins.State;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Http;
using Yaapic.Infrastructure.Plugins;
using Yaapic.Infrastructure.Storage;
using Yaapic.Scripting.Lua;
using Yaapic.Scripting.QuickJs;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions.Editing;
using Yaapic.ViewModels.Responses;
using Yaapic.ViewModels.Runner;
using Yaapic.ViewModels.Shell;
using static Yaapic.Infrastructure.Tests.EndToEnd.ScriptedShellFixture;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>
/// The sample plugins and the plugin system end to end (ADR 0033, 0034): the real composition, QuickJS and Lua engines, stores,
/// packages and a loopback server, over a temporary workspace and user data directory.
/// The natives come from <c>native/Build-Natives.ps1</c>; a missing library fails the tests instead of skipping them.
/// </summary>
public sealed class PluginsEndToEndTests : IDisposable
{
    private const string HmacId = "dev.yaapic.samples.hmac";
    private const string HttpieId = "dev.yaapic.samples.httpie";
    private const string NetId = "dev.yaapic.tests.netfixture";

    private readonly LoopbackServer _server = new();
    private readonly FakeDialogService _dialogs = new() { SaveFileAnswer = true };
    private readonly string _base = Path.Combine(Path.GetTempPath(), "yaapic-e2e-plugins-" + Guid.NewGuid().ToString("N"));
    private readonly HttpClientTransport _real = new(DefaultHttpClient.Create(), DefaultHttpClient.CreateNonRedirecting(), TimeSpan.FromSeconds(30));
    private readonly FakeHttpTransport _transport;
    private FolderDefinition? _folder;

    public PluginsEndToEndTests() => _transport = new FakeHttpTransport((request, ct) => _real.SendAsync(request, ct));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Workspace => Path.Combine(_base, "ws");

    private string UserData => Path.Combine(_base, "data");

    public void Dispose()
    {
        _server.Dispose();
        TempWorkspace.Delete(_base);
    }

    // The samples declare yaapic >=0.6.0; a development build is 0.0.0-dev, so the copies under test accept any version.
    private string CopyFolder(string source, string id, string parent)
    {
        var target = Path.Combine(parent, id);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination);
        }

        var manifest = Path.Combine(target, "plugin.yaml");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\">=0.6.0\"", "\">=0.0.0-0\"", StringComparison.Ordinal));
        return target;
    }

    private string CopySample(string sample, string id, string parent) =>
        CopyFolder(Path.Combine(AppContext.BaseDirectory, "samples-plugins", sample), id, parent);

    // What `yaapic-cli plugin pack` does: read the folder, write the package.
    private async Task<string> PackAsync(string folder)
    {
        var read = await FilePluginFolderStore.ReadFolderAsync(PluginLocation.User, Path.GetFileName(folder), folder, Ct);
        Assert.Empty(read.Problems);
        var package = Path.Combine(_base, "packages", Path.GetFileName(folder) + ".yaapic-plugin");
        Directory.CreateDirectory(Path.GetDirectoryName(package)!);
        await new ZipPluginPackageWriter().WriteAsync(read.Package!, package, Ct);
        return package;
    }

    private async Task<ShellViewModel> NewShellAsync()
    {
        var shell = AppComposition.CreateShell(
            Workspace, _dialogs, null, new TempVaultLocation(Path.Combine(_base, "vaults")), [new QuickJsEngine(), new LuaEngine()],
            userDataDirectory: UserData, transport: _transport);
        await shell.InitializeAsync();
        await shell.Plugins!.LoadAsync();
        return shell;
    }

    private async Task InstallAsync(ShellViewModel shell, string package, string id)
    {
        _dialogs.PickFileAnswer = package;
        await shell.Plugins!.InstallCommand.ExecuteAsync(null);
        Assert.Equal(PluginState.Enabled, shell.Plugins.Plugins.Single(p => p.Id == id).State);
    }

    private async Task<(string Name, Guid Id)> SaveRequestAsync(string name, string url, Func<HttpRequestDefinition, HttpRequestDefinition>? edit = null)
    {
        var collections = new FileCollectionStore(Workspace);
        if (_folder is null)
        {
            _folder = FolderDefinition.Create("Col");
            await collections.SaveFolderAsync(_folder, null, Ct);
        }

        var request = HttpRequestDefinition.Create(name) with { Url = url };
        request = edit?.Invoke(request) ?? request;
        await new FileRequestStore(Workspace).SaveAsync(request, Ct);
        await collections.MoveAsync(request.Id, _folder.Id, Ct);
        return (name, request.Id);
    }

    private static RequestAuth PluginAuth(string pluginId, string method, params (string Name, string Value)[] fields) =>
        RequestAuth.None with
        {
            Kind = AuthKind.Plugin,
            Plugin = new PluginAuthSettings(pluginId, method, [.. fields.Select(f => new KeyValueEntry(f.Name, f.Value))]),
        };

    private static string HmacOf(HashAlgorithmName algorithm, string key, string text) =>
        Convert.ToBase64String(algorithm == HashAlgorithmName.SHA256
            ? HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(text))
            : HMACSHA512.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(text)));

    private static async Task SendAsync(Yaapic.ViewModels.Requests.RequestEditorViewModel tab) => await tab.SendCommand.ExecuteAsync(null);

    private async Task AssertSignedAsync(Yaapic.ViewModels.Requests.RequestEditorViewModel tab, string url)
    {
        await SendAsync(tab);
        var headers = Json(tab);
        var date = headers.GetProperty("X-Date").GetString()!;
        Assert.Equal($"HMAC k1:{HmacOf(HashAlgorithmName.SHA256, "s3cret", $"GET\n{url}\n{date}")}", headers.GetProperty("Authorization").GetString());
    }

    [Fact]
    public async Task TheHttpieSampleGeneratesCodeAndContributesSnippets()
    {
        var package = await PackAsync(CopySample("httpie", HttpieId, Path.Combine(_base, "src")));
        var (_, id) = await SaveRequestAsync(
            "Create item",
            _server.BaseUrl + "/items",
            r => r with
            {
                Method = HttpMethodKind.Post,
                Headers = [new KeyValueEntry("X-Trace", "7")],
                Body = new RequestBody(BodyKind.Raw, RawContentType.Json, """{"name":"it's"}"""),
            });
        var shell = await NewShellAsync();

        await InstallAsync(shell, package, HttpieId);

        var generation = Open(shell, id).CreateCodeGeneration();
        await generation.InitializeAsync();
        generation.SelectedTarget = generation.Targets.Single(t => t.Id == $"plugin:{HttpieId}/httpie");
        await generation.Generation;
        Assert.Null(generation.Error);
        Assert.Equal("shell", generation.EditorLanguage);
        Assert.Equal(
            $"http --raw '{{\"name\":\"it'\\''s\"}}' POST '{_server.BaseUrl}/items' 'X-Trace:7' 'Content-Type:application/json'\n",
            generation.Code);

        await WaitForSnippetsAsync(shell, () =>
            ScriptSnippetCatalogue.For(lua: false, ScriptSnippetPhase.PostResponse).Any(s => s.Prefix == "statusok" && s.Name == "Test that the status is 200 (HTTPie sample)")
            && ScriptSnippetCatalogue.For(lua: true, ScriptSnippetPhase.PreRequest).Any(s => s.Prefix == "logurl")
            && ScriptSnippetCatalogue.For(lua: true, ScriptSnippetPhase.PostResponse).All(s => s.Prefix != "logurl")
            && ScriptSnippetCatalogue.For(lua: false, ScriptSnippetPhase.PreRequest).All(s => s.Prefix != "statusok"));
    }

    // The snippet list is process-wide and every shell composed by a parallel test resets it: reload to publish it again.
    private static async Task WaitForSnippetsAsync(ShellViewModel shell, Func<bool> condition)
    {
        for (var attempt = 0; attempt < 10 && !condition(); attempt++)
        {
            await shell.Plugins!.LoadAsync();
        }

        Assert.True(condition(), "The plugin snippets are not in the catalogue.");
    }

    [Fact]
    public async Task TheHmacSampleSignsASendAndARunnerRun()
    {
        var package = await PackAsync(CopySample("hmac-auth", HmacId, Path.Combine(_base, "src")));
        var url = _server.BaseUrl + "/headers";
        var (_, id) = await SaveRequestAsync(
            "Signed",
            url,
            r => r with
            {
                Auth = PluginAuth(HmacId, "hmac", ("keyId", "k1"), ("secret", "s3cret")),
                Scripts = new ScriptSet(
                    ScriptBlock.Empty,
                    new ScriptBlock(
                        ScriptLanguage.JavaScript,
                        "yaapic.test('signed', () => yaapic.expect(yaapic.response.json()['Authorization'].startsWith('HMAC k1:')).to.be.true);")),
            });
        var shell = await NewShellAsync();
        await InstallAsync(shell, package, HmacId);

        await AssertSignedAsync(Open(shell, id), url);

        var runner = shell.Runner!;
        runner.Open(shell.Collections.Roots.First(r => r.IsFolder).Node);
        await runner.RunCommand.ExecuteAsync(null);
        var row = Assert.Single(runner.Rows);
        Assert.Equal(RunRequestOutcome.Passed, row.Outcome);
        Assert.Single(row.Result.Tests);
    }

    [Fact]
    public async Task TheHmacSampleHonoursTheSha512Choice()
    {
        var package = await PackAsync(CopySample("hmac-auth", HmacId, Path.Combine(_base, "src")));
        var url = _server.BaseUrl + "/headers";
        var (_, id) = await SaveRequestAsync(
            "Signed 512", url, r => r with { Auth = PluginAuth(HmacId, "hmac", ("keyId", "k1"), ("secret", "s3cret"), ("algorithm", "sha512")) });
        var shell = await NewShellAsync();
        await InstallAsync(shell, package, HmacId);

        var tab = Open(shell, id);
        await SendAsync(tab);

        var headers = Json(tab);
        var date = headers.GetProperty("X-Date").GetString()!;
        Assert.Equal($"HMAC k1:{HmacOf(HashAlgorithmName.SHA512, "s3cret", $"GET\n{url}\n{date}")}", headers.GetProperty("Authorization").GetString());
    }

    [Fact]
    public async Task TheCsvSampleImportsAndExportsTheSameText()
    {
        var package = await PackAsync(CopySample("hmac-auth", HmacId, Path.Combine(_base, "src")));
        var shell = await NewShellAsync();
        await InstallAsync(shell, package, HmacId);
        const string csv = "name,method,url\nCreate,POST,http://x.test/b\nList,GET,http://x.test/a?b=1&c=2\n";
        var input = Path.Combine(_base, "inputs", "shop.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(input)!);
        await File.WriteAllTextAsync(input, csv, Ct);

        _dialogs.PickFileAnswer = input;
        var import = shell.CreateImport();
        await import.ChooseFileCommand.ExecuteAsync(null);
        Assert.Null(import.Error);
        Assert.Equal($"plugin:{HmacId}/csvreq", import.DetectedId);
        await import.ImportCommand.ExecuteAsync(null);
        Assert.True(import.IsDone, import.Error);

        var export = shell.CreateExport();
        await export.LoadAsync(null);
        export.SelectedFormat = export.Formats.Single(f => f.Id == $"plugin:{HmacId}/csvreq");
        export.SelectedCollection = export.Collections.Single(c => c.Name == "shop");
        await export.ExportCommand.ExecuteAsync(null);
        Assert.Null(export.Error);
        var (name, content) = Assert.Single(_dialogs.SavedFiles);
        Assert.Equal("shop.csv", name);
        Assert.Equal(csv, Encoding.UTF8.GetString(content).ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task ANetworkPluginFetchesItsTokenFromAGrantedHostOnly()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "EndToEnd", "plugins", NetId);
        var package = await PackAsync(CopyFolder(source, NetId, Path.Combine(_base, "src")));
        var url = _server.BaseUrl + "/headers";
        var (_, ok) = await SaveRequestAsync("Fetched", url, r => r with { Auth = PluginAuth(NetId, "token", ("tokenUrl", _server.BaseUrl + "/json")) });
        var (_, denied) = await SaveRequestAsync("Denied", url, r => r with { Auth = PluginAuth(NetId, "token", ("tokenUrl", "https://example.invalid/token")) });
        var shell = await NewShellAsync();
        await InstallAsync(shell, package, NetId);

        var tab = Open(shell, ok);
        await SendAsync(tab);
        Assert.Equal("Bearer abc123", Json(tab).GetProperty("Authorization").GetString());

        tab = Open(shell, denied);
        var before = _transport.Requests.Count;
        await SendAsync(tab);
        Assert.Equal(ResponseState.Failed, tab.Response.State);
        Assert.Contains("is not allowed to reach example.invalid", tab.Response.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains(shell.Console.Lines, l => l.Message.Contains("not allowed to", StringComparison.Ordinal) && l.Message.Contains("example.invalid", StringComparison.Ordinal));
        Assert.DoesNotContain(_transport.Requests.Skip(before), r => r.Url.Contains("example.invalid", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AWorkspaceCopyNeedsApprovalAndAChangedByteNeedsItAgain()
    {
        var folder = CopySample("hmac-auth", HmacId, Path.Combine(Workspace, "plugins"));
        var url = _server.BaseUrl + "/headers";
        var (_, id) = await SaveRequestAsync("Signed", url, r => r with { Auth = PluginAuth(HmacId, "hmac", ("keyId", "k1"), ("secret", "s3cret")) });
        var shell = await NewShellAsync();
        var tab = Open(shell, id);

        Assert.Equal(PluginState.NeedsReview, shell.Plugins!.Plugins.Single().State);
        await SendAsync(tab);
        Assert.Equal(ResponseState.Failed, tab.Response.State);
        Assert.Contains("not installed or not enabled", tab.Response.ErrorMessage, StringComparison.Ordinal);

        await shell.Plugins.Plugins.Single().ApproveCommand.ExecuteAsync(null);
        Assert.Equal(PluginState.Enabled, shell.Plugins.Plugins.Single().State);
        await AssertSignedAsync(tab, url);

        await File.AppendAllTextAsync(Path.Combine(folder, "main.lua"), "\n", Ct);
        await shell.Plugins.LoadAsync();
        Assert.Equal(PluginState.NeedsReview, shell.Plugins.Plugins.Single().State);
        await SendAsync(tab);
        Assert.Equal(ResponseState.Failed, tab.Response.State);
    }

    [Fact]
    public async Task AGeneratorThatNeverReturnsTimesOutAndTheAppStaysUsable()
    {
        const string id = "dev.yaapic.tests.spin";
        var folder = Path.Combine(_base, "src", id);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(
            Path.Combine(folder, "plugin.yaml"),
            $$"""
            apiVersion: 1
            id: {{id}}
            name: Spin
            version: 1.0.0
            publisher: Yaapic tests
            engines:
              yaapic: ">=0.0.0-0"
            runtime:
              language: javascript
              entry: main.js
            contributes:
              codeGenerators:
                - id: spin
                  name: Spin
                  editorLanguage: shell
                  function: generate
            """,
            Ct);
        await File.WriteAllTextAsync(Path.Combine(folder, "main.js"), "function generate(request) { while (true) {} }\n", Ct);
        var package = await PackAsync(folder);
        var (_, spinId) = await SaveRequestAsync("Spin", _server.BaseUrl + "/json");
        var shell = await NewShellAsync();
        await InstallAsync(shell, package, id);

        var generation = Open(shell, spinId).CreateCodeGeneration();
        var clock = Stopwatch.StartNew();
        generation.SelectedTarget = generation.Targets.Single(t => t.Id == $"plugin:{id}/spin");
        await generation.Generation;

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), $"The generation took {clock.Elapsed}.");
        Assert.StartsWith($"# The plugin {id} failed: ", generation.Code, StringComparison.Ordinal);
        Assert.Contains("timed out", generation.Code, StringComparison.OrdinalIgnoreCase);
        var tab = Open(shell, spinId);
        await SendAsync(tab);
        Assert.Equal(ResponseState.Completed, tab.Response.State);
    }
}
