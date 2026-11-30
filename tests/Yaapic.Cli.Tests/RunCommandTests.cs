using System.Security.Cryptography;
using System.Text;
using Yaapic.Infrastructure.Tests;
using Yaapic.Infrastructure.Tests.EndToEnd;

namespace Yaapic.Cli.Tests;

public sealed class RunCommandTests : IDisposable
{
    private readonly LoopbackServer _server = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-cli-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _server.Dispose();
        TempWorkspace.Delete(_root);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Quote(string v) => "\"" + v.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    private void Folder(string path, string name) =>
        Write($"requests/{path}/folder.yaml", $"version: 1\nid: {Guid.NewGuid():D}\nname: {name}\ndescription: \"\"\nvariables: []\nscripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: \"\"\n");

    private void Request(string folder, string name, string url, string? post = null)
    {
        var source = post is null ? "\"\"" : "|\n" + string.Concat(post.Split('\n').Select(l => "      " + l + "\n")).TrimEnd('\n');
        Write(
            $"requests/{folder}/{name.ToLowerInvariant()}.request.yaml",
            $"version: 1\nid: {Guid.NewGuid():D}\nname: {name}\nmethod: GET\nurl: {Quote(url)}\nparams: []\nheaders: []\nscripts:\n  preRequest:\n    language: javascript\n    source: \"\"\n  postResponse:\n    language: javascript\n    source: {source}\n");
    }

    private void Environment(string file, string name, string rows) =>
        Write($"environments/{file}.env.yaml", $"version: 1\nid: {Guid.NewGuid():D}\nname: {name}\nvariables:{rows}\n");

    private string Url(string path) => _server.BaseUrl + path;

    private string Snapshot() => !Directory.Exists(_root)
        ? "<none>"
        : string.Join(
            "\n",
            Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(p =>
                Path.GetRelativePath(_root, p) + (File.Exists(p) ? ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))) : "")));

    private async Task<(int Code, string Out, string Err)> Run(string[] extra, Dictionary<string, string?>? env = null, string folder = "Col", string? workspace = null)
    {
        var before = Snapshot();
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(["run", workspace ?? _root, "--folder", folder, .. extra], o, e, env ?? [], Ct);
        Assert.Equal(before, Snapshot());
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    private static string Summary(string stdout) => stdout.TrimEnd('\n').Split('\n')[^1] + "\n";

    private void TwoPassing()
    {
        Folder("Col", "Col");
        Request("Col", "R1", Url("/status/200"));
        Request("Col", "R2", Url("/status/201"));
    }

    [Fact]
    public async Task Missing_workspace_gives_3_and_creates_nothing()
    {
        var missing = Path.Combine(_root, "nope");
        var (code, o, e) = await Run([], workspace: missing);
        Assert.Equal(3, code);
        Assert.Equal("", o);
        Assert.Equal($"error: workspace '{missing}' does not exist\n", e);
        Assert.False(Directory.Exists(missing));
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public async Task Unknown_folder_gives_3()
    {
        TwoPassing();
        var (code, _, e) = await Run([], folder: "Other");
        Assert.Equal(3, code);
        Assert.Equal("error: no folder 'Other' in the workspace\n", e);
    }

    [Fact]
    public async Task Empty_folder_gives_3()
    {
        Folder("Col", "Col");
        var (code, _, e) = await Run([]);
        Assert.Equal(3, code);
        Assert.Equal("error: the folder 'Col' has no requests\n", e);
    }

    [Fact]
    public async Task Unknown_environment_gives_3()
    {
        TwoPassing();
        var (code, _, e) = await Run(["--environment", "Dev"]);
        Assert.Equal(3, code);
        Assert.Equal("error: no environment named 'Dev'\n", e);
    }

    [Fact]
    public async Task Duplicated_environment_name_gives_3()
    {
        TwoPassing();
        Environment("a", "Dev", " []");
        Environment("b", "Dev", " []");
        var (code, _, e) = await Run(["--environment", "Dev"]);
        Assert.Equal(3, code);
        Assert.Equal("error: 2 environments are named 'Dev'\n", e);
    }

    [Fact]
    public async Task Missing_data_file_gives_3()
    {
        TwoPassing();
        var file = Path.Combine(_root, "missing.csv");
        var (code, _, e) = await Run(["--data", file]);
        Assert.Equal(3, code);
        Assert.StartsWith($"error: data file '{file}': ", e);
    }

    [Fact]
    public async Task Invalid_data_file_gives_3()
    {
        TwoPassing();
        Write("data.json", "[1, 2");
        var file = Path.Combine(_root, "data.json");
        var (code, _, e) = await Run(["--data", file]);
        Assert.Equal(3, code);
        Assert.StartsWith($"error: data file '{file}': ", e);
    }

    [Fact]
    public async Task Two_passing_requests_give_0_and_a_summary_line()
    {
        TwoPassing();
        var (code, o, e) = await Run([]);
        Assert.Equal(0, code);
        Assert.Equal("completed: 2 sent, 0 skipped, 0 errors, 0 failed; tests 0 passed, 0 failed\n", Summary(o));
        Assert.Equal("", e);
    }

    [Fact]
    public async Task A_failing_test_gives_1()
    {
        Folder("Col", "Col");
        Request("Col", "R1", Url("/echo"), "yaapic.test('bad', () => yaapic.expect(1).to.equal(2));");
        var (code, o, _) = await Run([]);
        Assert.Equal(1, code);
        Assert.Equal("completed: 1 sent, 0 skipped, 0 errors, 1 failed; tests 0 passed, 1 failed\n", Summary(o));
    }

    [Fact]
    public async Task A_send_error_gives_1()
    {
        Folder("Col", "Col");
        Request("Col", "R1", $"http://127.0.0.1:{TestPorts.Next()}/");
        var (code, o, _) = await Run([]);
        Assert.Equal(1, code);
        Assert.StartsWith("completed: 0 sent, 0 skipped, 1 errors, 0 failed;", Summary(o));
    }

    [Fact]
    public async Task Data_file_rows_set_the_iteration_count_and_iterations_overrides_it()
    {
        Folder("Col", "Col");
        Request("Col", "R1", Url("/echo?u={{user}}"));
        Write("users.csv", "user\nalice\nbob\ncarol\n");
        var file = Path.Combine(_root, "users.csv");

        var (code, o, _) = await Run(["--data", file]);
        Assert.Equal(0, code);
        Assert.StartsWith("completed: 3 sent", Summary(o));
        Assert.Contains("/echo?u=carol", _server.Hits);

        var (code2, o2, _) = await Run(["--data", file, "--iterations", "2"]);
        Assert.Equal(0, code2);
        Assert.StartsWith("completed: 2 sent", Summary(o2));
    }

    [Fact]
    public async Task An_override_reaches_the_request_and_an_unset_secret_warns()
    {
        Folder("Col", "Col");
        Request("Col", "R1", Url("/echo?t={{token}}&k={{apikey}}"));
        Environment("dev", "Dev", "\n- key: apikey\n  value: \"\"\n  enabled: true\n  secret: true\n- key: other\n  value: \"\"\n  enabled: true\n  secret: true");

        var (code, _, e) = await Run(["--environment", "Dev"], new() { ["YAAPIC_VAR_token"] = "tok-1", ["YAAPIC_VAR_other"] = "x" });

        Assert.Equal(0, code);
        Assert.Contains("/echo?t=tok-1&k=", _server.Hits);
        Assert.Equal("warning: secret variable 'apikey' has no value; set YAAPIC_VAR_apikey (yaapic-cli does not read the vault)\n", e);
    }

    [Fact]
    public async Task SetNextRequest_null_after_a_pass_gives_0_with_status_stopped()
    {
        Folder("Col", "Col");
        Request("Col", "R1", Url("/echo"), "yaapic.test('ok', () => yaapic.expect(1).to.equal(1));\nyaapic.execution.setNextRequest(null);");
        Request("Col", "R2", Url("/echo"));
        var (code, o, _) = await Run([]);
        Assert.Equal(0, code);
        Assert.Equal("stopped: 1 sent, 0 skipped, 0 errors, 0 failed; tests 1 passed, 0 failed\n", Summary(o));
    }
}
