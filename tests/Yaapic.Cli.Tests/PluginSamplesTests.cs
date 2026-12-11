using Yaapic.Infrastructure.Tests;
using Yaapic.Infrastructure.Tests.EndToEnd;

namespace Yaapic.Cli.Tests;

/// <summary>The sample plugins under <c>samples/plugins</c> through <c>yaapic-cli plugin validate</c> and <c>yaapic-cli run</c>.</summary>
public sealed class PluginSamplesTests : IDisposable
{
    private const string HmacId = "dev.yaapic.samples.hmac";

    private readonly LoopbackServer _server = new();
    private readonly string _base = Path.Combine(Path.GetTempPath(), "yaapic-cli-samples-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _server.Dispose();
        TempWorkspace.Delete(_base);
    }

    // The plugin folder is named after its id; the sample's range (>=0.6.0) does not include a development build (0.0.0-dev).
    private string Copy(string sample, string id, string parent, bool acceptAnyVersion)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "samples-plugins", sample);
        var target = Path.Combine(parent, id);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination);
        }

        if (acceptAnyVersion)
        {
            var manifest = Path.Combine(target, "plugin.yaml");
            File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\">=0.6.0\"", "\">=0.0.0-0\"", StringComparison.Ordinal));
        }

        return target;
    }

    private static async Task<(int Code, string Out, string Err)> RunAsync(string currentDirectory, params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(args, o, e, new Dictionary<string, string?>(), Ct, currentDirectory);
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("httpie", "dev.yaapic.samples.httpie")]
    [InlineData("hmac-auth", HmacId)]
    public async Task Every_sample_validates_and_packs(string sample, string id)
    {
        var folder = Copy(sample, id, Path.Combine(_base, "src"), acceptAnyVersion: false);

        var (code, o, _) = await RunAsync(_base, "plugin", "validate", folder);
        Assert.Equal(0, code);
        Assert.StartsWith($"OK {id} 1.0.0\n", o, StringComparison.Ordinal);

        var package = Path.Combine(_base, id + ".yaapic-plugin");
        Assert.Equal(0, (await RunAsync(_base, "plugin", "pack", folder, "--output", package)).Code);
        Assert.Equal(0, (await RunAsync(_base, "plugin", "validate", package)).Code);
    }

    [Fact]
    public async Task The_hmac_sample_signs_a_cli_run_with_trusted_workspace_plugins()
    {
        var root = Path.Combine(_base, "ws");
        Copy("hmac-auth", HmacId, Path.Combine(root, "plugins"), acceptAnyVersion: true);
        Write(
            Path.Combine(root, "requests", "Col", "folder.yaml"),
            $"version: 1\nid: {Guid.NewGuid():D}\nname: Col\ndescription: \"\"\nvariables: []\nscripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: \"\"\n");
        Write(
            Path.Combine(root, "requests", "Col", "signed.request.yaml"),
            $"version: 1\nid: {Guid.NewGuid():D}\nname: Signed\nmethod: GET\nurl: \"{_server.BaseUrl}/headers\"\nparams: []\nheaders: []\n"
            + $"auth:\n  type: plugin\n  plugin:\n    id: {HmacId}\n    method: hmac\n    fields:\n      keyId: k1\n      secret: s3cret\n"
            + "scripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: |\n"
            + "      const parts = yaapic.response.json()['Authorization'].split(':');\n"
            + "      yaapic.test('signed', () => yaapic.expect(parts[0]).to.equal('HMAC k1'));\n"
            + "      yaapic.test('sha256 in base64', () => yaapic.expect(parts[1].length).to.equal(44));\n"
            + "      yaapic.test('dated', () => yaapic.expect(yaapic.response.json()['X-Date']).to.match(/^[0-9]{13}$/));\n");

        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(
            ["run", root, "--folder", "Col", "--trust-workspace-plugins"], o, e, new Dictionary<string, string?>(), Ct, userDataDirectory: Path.Combine(_base, "data"));

        Assert.True(code == 0, o.ToString() + e);
        Assert.Contains("tests 3 passed, 0 failed", o.ToString(), StringComparison.Ordinal);
    }

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new System.Text.UTF8Encoding(false));
    }
}
