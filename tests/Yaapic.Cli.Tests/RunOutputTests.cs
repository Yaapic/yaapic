using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Yaapic.Core.Import;
using Yaapic.Core.Runner;
using Yaapic.Infrastructure.Tests;
using Yaapic.Infrastructure.Tests.EndToEnd;

namespace Yaapic.Cli.Tests;

public sealed class RunOutputTests : IDisposable
{
    private const string Failing = "yaapic.test('bad', () => yaapic.expect(1).to.equal(2));";
    private readonly LoopbackServer _server = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-cli-out-" + Guid.NewGuid().ToString("N"));
    private readonly string _cwd = Path.Combine(Path.GetTempPath(), "yaapic-cli-cwd-" + Guid.NewGuid().ToString("N"));

    public RunOutputTests() => Directory.CreateDirectory(_cwd);

    public void Dispose()
    {
        _server.Dispose();
        TempWorkspace.Delete(_root);
        TempWorkspace.Delete(_cwd);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Indent(string s) => string.Concat(s.Split('\n').Select(l => "      " + l + "\n")).TrimEnd('\n');

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    private void Folder() =>
        Write("requests/Col/folder.yaml", $"version: 1\nid: {Guid.NewGuid():D}\nname: Col\ndescription: \"\"\nvariables: []\nscripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: \"\"\n");

    private void Request(string name, string path, string pre = "", string post = "") =>
        Write(
            $"requests/Col/{name.ToLowerInvariant()}.request.yaml",
            $"version: 1\nid: {Guid.NewGuid():D}\nname: {name}\nmethod: GET\nurl: \"{_server.BaseUrl}{path}\"\nparams: []\nheaders: []\nscripts:\n  preRequest:\n    language: javascript\n    source: {(pre.Length == 0 ? "\"\"" : "|\n" + Indent(pre))}\n  postResponse:\n    language: javascript\n    source: {(post.Length == 0 ? "\"\"" : "|\n" + Indent(post))}\n");

    private async Task<(int Code, string Out, string Err)> Run(string[] extra, Dictionary<string, string?>? env = null, CancellationToken? ct = null)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(["run", _root, "--folder", "Col", .. extra], o, e, env ?? [], ct ?? Ct, _cwd);
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Prints_one_line_per_request_and_the_summary()
    {
        Folder();
        Request("A", "/status/200");
        Request("B", "/echo", post: Failing);
        Request("C", $"/x", pre: "");
        File.WriteAllText(Path.Combine(_root, "requests/Col/c.request.yaml"), File.ReadAllText(Path.Combine(_root, "requests/Col/c.request.yaml")).Replace(_server.BaseUrl + "/x", $"http://127.0.0.1:{TestPorts.Next()}/", StringComparison.Ordinal));

        var (code, o, _) = await Run(["--iterations", "2"]);

        Assert.Equal(1, code);
        var lines = o.TrimEnd('\n').Split('\n');
        Assert.Equal("Running 'Col': 3 requests x 2 iterations", lines[0]);
        string[] expected =
        [
            @"^Iteration \d/2$",
            @"^  PASS  GET Col/A -> 200 \(\d+ ms\)$",
            @"^  FAIL  GET Col/B -> 200 \(\d+ ms\)$",
            @"^        x bad: .+$",
            @"^  ERROR GET Col/C \(\d+ ms\): .+$",
        ];
        for (var it = 0; it < 2; it++)
        {
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.Matches(expected[i], lines[1 + it * 5 + i]);
            }
        }

        Assert.Equal("Iteration 1/2", lines[1]);
        Assert.Equal("Iteration 2/2", lines[6]);
        Assert.Equal("completed: 4 sent, 0 skipped, 2 errors, 2 failed; tests 0 passed, 2 failed", lines[^1]);
    }

    [Fact]
    public async Task One_iteration_prints_no_iteration_line_and_a_skip_has_no_duration()
    {
        Folder();
        Request("A", "/status/200", pre: "yaapic.execution.skipRequest();");
        var (code, o, _) = await Run([]);
        Assert.Equal(0, code);
        Assert.DoesNotContain("Iteration", o, StringComparison.Ordinal);
        Assert.Contains("\n  SKIP  GET Col/A\n", o, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Json_report_is_written_and_the_directory_created()
    {
        Folder();
        Request("A", "/echo", post: Failing);
        var file = Path.Combine(_cwd, "out", "r.json");
        var (code, o, _) = await Run(["--reporter", "json", "--output", file]);
        Assert.Equal(1, code);
        var text = File.ReadAllText(file);
        _ = DataNodeJson.Parse(text);
        Assert.Contains("\"schema\": \"yaapic-run/1\"", text, StringComparison.Ordinal);
        Assert.Contains($"Report (json): {file}\n", o, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Junit_report_without_output_uses_the_suggested_name_in_the_current_directory()
    {
        Folder();
        Request("A", "/status/200");
        var (code, o, _) = await Run(["--reporter", "junit"]);
        Assert.Equal(0, code);
        var path = Directory.GetFiles(_cwd).Single();
        Assert.Contains($"Report (junit): {path}\n", o, StringComparison.Ordinal);
        Assert.Matches(@"^.+\.xml$", Path.GetFileName(path));
        using var reader = XmlReader.Create(path);
        while (reader.Read())
        {
        }
    }

    [Fact]
    public async Task An_unwritable_output_gives_3_even_when_the_run_failed()
    {
        Folder();
        Request("A", "/echo", post: Failing);
        var (code, _, e) = await Run(["--reporter", "json", "--output", _cwd]);
        Assert.Equal(3, code);
        Assert.StartsWith($"error: cannot write the report '{_cwd}': ", e);
    }

    [Fact]
    public async Task A_canceled_run_gives_130_and_still_writes_the_report()
    {
        Folder();
        Request("A", "/delay/10000");
        var file = Path.Combine(_cwd, "c.json");
        using var cts = new CancellationTokenSource(2000); // cold CI runners need well over 300 ms to print the first line
        var (code, o, _) = await Run(["--reporter", "json", "--output", file], ct: cts.Token);
        Assert.Equal(130, code);
        Assert.StartsWith("Running", o, StringComparison.Ordinal);
        Assert.Contains("canceled", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_secret_value_is_masked_on_stdout_and_in_both_reports()
    {
        Folder();
        Request("A", "/echo", post: "yaapic.test('leak', () => yaapic.expect(yaapic.variables.get('token')).to.equal('nope'));");
        var json = Path.Combine(_cwd, "s.json");
        var xml = Path.Combine(_cwd, "s.xml");
        var env = new Dictionary<string, string?> { ["YAAPIC_VAR_token"] = "s3cr3t-value" };
        var (_, o1, _) = await Run(["--reporter", "json", "--output", json], env);
        var (_, o2, _) = await Run(["--reporter", "junit", "--output", xml], env);
        Assert.DoesNotContain("s3cr3t-value", o1 + o2 + File.ReadAllText(json) + File.ReadAllText(xml), StringComparison.Ordinal);
        Assert.Contains("••••", o1, StringComparison.Ordinal);
        Assert.Contains("••••", File.ReadAllText(json), StringComparison.Ordinal);
        Assert.Contains("••••", File.ReadAllText(xml), StringComparison.Ordinal);
    }
}
