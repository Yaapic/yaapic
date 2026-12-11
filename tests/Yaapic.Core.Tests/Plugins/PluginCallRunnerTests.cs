using System.Text;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Secrets;
using Yaapic.Core.Updates;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginCallRunnerTests
{
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private const string Id = "com.example.acme";

    private readonly FakePluginRuntime _runtime = new();
    private readonly List<(ConsoleEntry Entry, string Origin)> _console = [];
    private readonly ManualTimeProvider _clock = new(DateTimeOffset.UnixEpoch);

    private PluginCallRunner Runner() => new(
        _runtime,
        new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.Unknown, "x"))),
        new FixedSecretRedactor(["s3cret-value"]),
        _clock,
        (e, o) => _console.Add((e, o)));

    private static async Task<PluginEntry> EntryAsync(string[]? granted = null)
    {
        var manifest = $$"""
            { "apiVersion": 1, "id": "{{Id}}", "name": "N", "version": "1.0.0", "publisher": "P",
              "engines": { "yaapic": ">=0.1.0" },
              "runtime": { "language": "javascript", "entry": "main.js" },
              "permissions": { "network": ["declared.example.com"] },
              "contributes": { "codeGenerators": [{ "id": "g", "name": "G", "editorLanguage": "shell", "function": "generate" }] } }
            """;
        var package = new PluginPackage([
            new PluginFile("plugin.yaml", Encoding.UTF8.GetBytes(manifest)),
            new PluginFile("main.js", Encoding.UTF8.GetBytes("// source")),
        ]);
        var folders = new InMemoryPluginFolderStore();
        folders.Folders.Add(new PluginFolder(PluginLocation.User, Id, folders.PathOf(PluginLocation.User, Id), package, []));
        var state = new InMemoryPluginStateStore
        {
            Approvals = [new PluginApproval($"user/{Id}", "1.0.0", PluginContentHash.Compute(package.Files), granted ?? [], true, DateTimeOffset.UnixEpoch)],
        };
        var catalog = new PluginCatalog(folders, state, new PluginManifestParser(new JsonYaml()), new AppInfo(AppVersion.Parse("0.6.0")), () => null);
        await catalog.ReloadAsync(CancellationToken.None);
        return Assert.Single(catalog.Plugins);
    }

    [Fact]
    public async Task Input_reaches_the_runtime_and_console_is_redacted_and_forwarded()
    {
        var entry = await EntryAsync();
        _runtime.When("generate", new PluginCallResult(
            PluginCallStatus.Succeeded, "\"ok\"", null,
            [new ConsoleEntry(DateTimeOffset.UnixEpoch, ConsoleLevel.Log, ConsoleSource.Script, "token s3cret-value here")], TimeSpan.Zero));

        var result = await Runner().RunAsync(entry, PluginCallKind.CodeGenerator, "generate", "{\"a\":1}", CancellationToken.None);

        var call = Assert.Single(_runtime.Calls);
        Assert.Equal("{\"a\":1}", call.InputJson);
        Assert.Equal("// source", call.Source);
        Assert.Equal(ScriptLanguage.JavaScript, call.Language);
        Assert.True(result.IsSuccess);
        var (forwarded, origin) = Assert.Single(_console);
        Assert.Equal($"plugin:{Id}", origin);
        Assert.DoesNotContain("s3cret-value", forwarded.Message);
        Assert.DoesNotContain("s3cret-value", Assert.Single(result.Console).Message);
    }

    [Fact]
    public async Task Failure_writes_a_redacted_warn_line()
    {
        var entry = await EntryAsync();
        _runtime.When("generate", new PluginCallResult(PluginCallStatus.Failed, null, "bad s3cret-value", [], TimeSpan.Zero));

        var result = await Runner().RunAsync(entry, PluginCallKind.CodeGenerator, "generate", "{}", CancellationToken.None);

        Assert.DoesNotContain("s3cret-value", result.Error);
        var (line, _) = Assert.Single(_console);
        Assert.Equal(ConsoleLevel.Warn, line.Level);
        Assert.Equal(Strings.PluginRunFailed(Id, result.Error), line.Message);
    }

    [Fact]
    public async Task Timeout_without_error_uses_the_status_text()
    {
        var entry = await EntryAsync();
        _runtime.When("generate", new PluginCallResult(PluginCallStatus.TimedOut, null, null, [], TimeSpan.Zero));

        await Runner().RunAsync(entry, PluginCallKind.CodeGenerator, "generate", "{}", CancellationToken.None);

        Assert.Equal(Strings.PluginRunFailed(Id, Strings.PluginRunTimedOut), Assert.Single(_console).Entry.Message);
    }

    [Fact]
    public async Task Host_uses_the_granted_hosts()
    {
        var entry = await EntryAsync(["granted.example.com"]);
        _runtime.Returns("auth", "{}");

        await Runner().RunAsync(entry, PluginCallKind.Auth, "auth", "{}", CancellationToken.None);

        var host = _runtime.Calls[0].Host;
        Assert.Throws<PluginHostException>(() => host.Send(new PluginHttpRequest("GET", "https://declared.example.com/", [], null)));
        Assert.Contains("declared.example.com", Assert.Single(_console).Entry.Message);
    }
}
