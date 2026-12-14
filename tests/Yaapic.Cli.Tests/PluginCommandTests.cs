using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Infrastructure.Plugins;
using Yaapic.Infrastructure.Tests;
using Yaapic.Infrastructure.Tests.EndToEnd;

namespace Yaapic.Cli.Tests;

public sealed class PluginCommandTests : IDisposable
{
    private const string Id = "com.example.acme";

    private const string Source = "function sign(input) { console.warn('signing ' + input.fields.key); return { headers: [{ name: 'X-Sig', value: 'sig-' + input.fields.key }] }; }\n";

    private readonly LoopbackServer _server = new();
    private readonly string _base = Path.Combine(Path.GetTempPath(), "yaapic-cli-plugin-" + Guid.NewGuid().ToString("N"));

    private string Root => Path.Combine(_base, "ws");

    private string Data => Path.Combine(_base, "data");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _server.Dispose();
        TempWorkspace.Delete(_base);
    }

    private static string Manifest(string version = "1.0.0", string yaapic = ">=0.0.0-0", string id = Id) => $$"""
        { "apiVersion": 1, "id": "{{id}}", "name": "Acme", "version": "{{version}}", "publisher": "P",
          "engines": { "yaapic": "{{yaapic}}" },
          "runtime": { "language": "javascript", "entry": "main.js" },
          "contributes": { "authMethods": [{ "id": "hmac", "name": "HMAC", "function": "sign", "fields": [{ "name": "key", "label": "Key" }] }] } }
        """;

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    private string PluginFolder(string parent, string id = Id, string? manifest = null, bool withEntry = true)
    {
        var dir = Path.Combine(parent, id);
        Write(Path.Combine(dir, "plugin.yaml"), manifest ?? Manifest(id: id));
        if (withEntry)
        {
            Write(Path.Combine(dir, "main.js"), Source);
        }

        return dir;
    }

    private async Task ApproveUserPluginAsync()
    {
        var dir = PluginFolder(Path.Combine(Data, "Yaapic", "plugins"));
        var files = new[] { "plugin.yaml", "main.js" }.Select(f => new PluginFile(f, File.ReadAllBytes(Path.Combine(dir, f)))).ToList();
        await new FilePluginStateStore(Data).SaveAsync(
            [new PluginApproval(PluginStateKey.For(PluginLocation.User, Id, null), "1.0.0", PluginContentHash.Compute(files), [], true, DateTimeOffset.UnixEpoch)], Ct);
    }

    private void SignedRequest()
    {
        var folderId = Guid.NewGuid().ToString("D");
        Write(
            Path.Combine(Root, "requests", "Col", "folder.yaml"),
            $"version: 1\nid: {folderId}\nname: Col\ndescription: \"\"\nvariables: []\nscripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: \"\"\n");
        Write(
            Path.Combine(Root, "requests", "Col", "r1.request.yaml"),
            $"version: 1\nid: {Guid.NewGuid():D}\nname: R1\nmethod: GET\nurl: \"{_server.BaseUrl}/headers\"\nparams: []\nheaders: []\n"
            + $"auth:\n  type: plugin\n  plugin:\n    id: {Id}\n    method: hmac\n    fields:\n      key: k1\n"
            + "scripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: |\n      yaapic.test('signed', () => yaapic.expect(yaapic.response.json()['X-Sig']).to.equal('sig-k1'));\n");
    }

    private static string Snapshot(string dir) => !Directory.Exists(dir)
        ? "<none>"
        : string.Join(
            "\n",
            Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
                .Select(p => Path.GetRelativePath(dir, p) + ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))));

    private async Task<(int Code, string Out, string Err)> RunAsync(params string[] extra)
    {
        var before = Snapshot(Data) + Snapshot(Root);
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(["run", Root, "--folder", "Col", .. extra], o, e, new Dictionary<string, string?>(), Ct, userDataDirectory: Data);
        Assert.Equal(before, Snapshot(Data) + Snapshot(Root));
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    private async Task<(int Code, string Out, string Err)> PluginAsync(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(["plugin", .. args], o, e, new Dictionary<string, string?>(), Ct, _base);
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task An_approved_user_plugin_signs_the_request_and_its_warnings_reach_stderr()
    {
        await ApproveUserPluginAsync();
        SignedRequest();

        var (code, o, e) = await RunAsync();

        Assert.True(code == 0, o + e);
        Assert.Contains("tests 1 passed, 0 failed", o, StringComparison.Ordinal);
        Assert.DoesNotContain("warning: plugin", e, StringComparison.Ordinal);
        Assert.Contains("[plugin:com.example.acme] signing k1", e, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_plugins_fails_the_request_with_the_not_installed_message()
    {
        await ApproveUserPluginAsync();
        SignedRequest();

        var (code, o, e) = await RunAsync("--no-plugins");

        Assert.Equal(1, code);
        Assert.Contains("1 errors", o, StringComparison.Ordinal);
        Assert.DoesNotContain("warning: plugin", e, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unapproved_workspace_plugin_fails_unless_it_is_trusted_and_nothing_is_saved()
    {
        PluginFolder(Path.Combine(Root, "plugins"));
        SignedRequest();

        var (code, o, e) = await RunAsync();
        Assert.Equal(1, code);
        Assert.Contains("1 errors", o, StringComparison.Ordinal);
        Assert.Contains($"warning: plugin '{Id}' is not enabled (NeedsReview", e, StringComparison.Ordinal);

        var (code2, o2, _) = await RunAsync("--trust-workspace-plugins");
        Assert.Equal(0, code2);
        Assert.Contains("tests 1 passed, 0 failed", o2, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Data, "Yaapic", "plugins.json")));
    }

    [Fact]
    public async Task Validate_accepts_a_folder_and_a_package_and_reports_incompatibility_as_a_warning()
    {
        var dir = PluginFolder(Path.Combine(_base, "src"));
        var (code, o, _) = await PluginAsync("validate", dir);
        Assert.Equal((0, "OK com.example.acme 1.0.0\n"), (code, o));

        var package = Path.Combine(_base, "p.yaapic-plugin");
        Assert.Equal(0, (await PluginAsync("pack", dir, "--output", package)).Code);
        var (code2, o2, _) = await PluginAsync("validate", package);
        Assert.Equal((0, "OK com.example.acme 1.0.0\n"), (code2, o2));

        var future = PluginFolder(Path.Combine(_base, "future"), manifest: Manifest(yaapic: ">=99.0.0"));
        var (code3, o3, _) = await PluginAsync("validate", future);
        Assert.Equal(0, code3);
        Assert.StartsWith("OK com.example.acme 1.0.0\nwarning: ", o3, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_lists_problems_and_exits_1()
    {
        var missingEntry = PluginFolder(Path.Combine(_base, "a"), withEntry: false);
        var (code, o, _) = await PluginAsync("validate", missingEntry);
        Assert.Equal(1, code);
        Assert.DoesNotContain("OK", o, StringComparison.Ordinal);
        Assert.Contains("main.js", o, StringComparison.Ordinal);

        var wrongName = PluginFolder(Path.Combine(_base, "b"), "other.name", Manifest());
        var (code2, o2, _) = await PluginAsync("validate", wrongName);
        Assert.Equal(1, code2);
        Assert.Contains(Id, o2, StringComparison.Ordinal);

        var notZip = Path.Combine(_base, "bad.yaapic-plugin");
        Write(notZip, "not a zip");
        Assert.Equal(1, (await PluginAsync("validate", notZip)).Code);
        Assert.Equal(3, (await PluginAsync("validate", Path.Combine(_base, "missing"))).Code);
    }

    [Fact]
    public async Task Pack_is_repeatable_and_its_output_validates()
    {
        var dir = PluginFolder(Path.Combine(_base, "src"));
        var one = Path.Combine(_base, "one.yaapic-plugin");
        var two = Path.Combine(_base, "two.yaapic-plugin");

        var (code, o, _) = await PluginAsync("pack", dir, "--output", one);
        Assert.Equal(0, code);
        Assert.StartsWith($"OK {Id} 1.0.0\n{one}\n", o, StringComparison.Ordinal);
        Assert.Equal(0, (await PluginAsync("pack", dir, "--output", two)).Code);
        Assert.Equal(File.ReadAllBytes(one), File.ReadAllBytes(two));
        Assert.Equal(0, (await PluginAsync("validate", one)).Code);
        using (var zip = ZipFile.OpenRead(one))
        {
            Assert.Equal(["main.js", "plugin.yaml"], zip.Entries.Select(x => x.FullName).Order(StringComparer.Ordinal));
        }

        var (code2, o2, _) = await PluginAsync("pack", dir);
        Assert.Equal(0, code2);
        Assert.True(File.Exists(Path.Combine(_base, $"{Id}-1.0.0.yaapic-plugin")));
        Assert.Contains($"{Id}-1.0.0.yaapic-plugin", o2, StringComparison.Ordinal);

        var broken = PluginFolder(Path.Combine(_base, "broken"), withEntry: false);
        Assert.Equal(1, (await PluginAsync("pack", broken)).Code);
    }
}
