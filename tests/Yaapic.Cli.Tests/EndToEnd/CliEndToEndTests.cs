using System.Security.Cryptography;
using System.Text;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Storage;
using Yaapic.Infrastructure.Tests;
using Yaapic.Infrastructure.Tests.EndToEnd;

namespace Yaapic.Cli.Tests.EndToEnd;

/// <summary>
/// <c>CliProgram.RunAsync</c> end to end: real QuickJS and Lua engines (built by <c>native/Build-Natives.ps1</c>; a missing library fails
/// the tests), real file stores and loopback servers. Every run must leave the workspace tree untouched.
/// </summary>
public sealed class CliEndToEndTests : IDisposable
{
    private const string Password = "pw-Secret-4711";

    private readonly LoopbackServer _server = new();
    private readonly AuthStubServer _auth = new(DateTimeOffset.UtcNow);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-cli-e2e-" + Guid.NewGuid().ToString("N"));
    private readonly string _out = Path.Combine(Path.GetTempPath(), "yaapic-cli-e2e-out-" + Guid.NewGuid().ToString("N"));
    private readonly FileCollectionStore _collections;
    private readonly FileRequestStore _requests;

    public CliEndToEndTests()
    {
        Directory.CreateDirectory(_root);
        _collections = new FileCollectionStore(_root);
        _requests = new FileRequestStore(_root);
    }

    public void Dispose()
    {
        _server.Dispose();
        _auth.Dispose();
        TempWorkspace.Delete(_root);
        TempWorkspace.Delete(_out);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Url(string path) => _server.BaseUrl + path;

    private static ScriptBlock Js(string source) => new(ScriptLanguage.JavaScript, source);

    private static ScriptBlock Lua(string source) => new(ScriptLanguage.Lua, source);

    private async Task<Guid> FolderAsync(string name, Guid? parent = null, ScriptBlock? pre = null)
    {
        var folder = FolderDefinition.Create(name) with { Scripts = new ScriptSet(pre ?? ScriptBlock.Empty, ScriptBlock.Empty) };
        await _collections.SaveFolderAsync(folder, parent, Ct);
        return folder.Id;
    }

    private async Task RequestAsync(
        Guid folder, string name, string url, ScriptBlock? post = null, ScriptBlock? pre = null, KeyValueEntry[]? headers = null, RequestAuth? auth = null)
    {
        var request = HttpRequestDefinition.Create(name) with
        {
            Url = url,
            Headers = headers ?? [],
            Auth = auth ?? RequestAuth.None,
            Scripts = new ScriptSet(pre ?? ScriptBlock.Empty, post ?? ScriptBlock.Empty),
        };
        await _requests.SaveAsync(request, Ct);
        await _collections.MoveAsync(request.Id, folder, Ct);
    }

    private Task EnvironmentAsync(string name, params KeyValueEntry[] rows) =>
        new FileEnvironmentStore(_root).SaveAsync(EnvironmentDefinition.Create(name) with { Variables = rows }, Ct);

    private string Snapshot() => string.Join(
        "\n",
        Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(p =>
            Path.GetRelativePath(_root, p) + (File.Exists(p) ? ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))) : "")));

    private async Task<(int Code, string Out, string Err)> RunAsync(string folder, string[]? extra = null, Dictionary<string, string?>? env = null)
    {
        var before = Snapshot();
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(["run", _root, "--folder", folder, .. extra ?? []], o, e, env ?? [], Ct, _out);
        Assert.Equal(before, Snapshot());
        Assert.False(Directory.Exists(Path.Combine(_root, ".yaapic")));
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    private static string Summary(string stdout) => stdout.TrimEnd('\n').Split('\n')[^1];

    private static string Pass(string script) => $"yaapic.test('t', () => {{ {script} }});";

    [Fact]
    public async Task Collection_and_folder_scripts_run_in_order_in_two_languages()
    {
        var col = await FolderAsync("Col", pre: Js("yaapic.variables.set('trail', 'collection');"));
        var sub = await FolderAsync(
            "Sub", col, Lua("yaapic.variables.set('trail', yaapic.variables.get('trail') .. '>folder')\nyaapic.request.headers.add{ key = 'X-Trail', value = yaapic.variables.get('trail') }"));
        await RequestAsync(sub, "R1", Url("/headers"), Js(Pass("yaapic.expect(yaapic.response.json()['X-Trail']).to.equal('collection>folder');")));

        var (code, o, e) = await RunAsync("Col/Sub");

        Assert.Equal(0, code);
        Assert.Contains("PASS", o, StringComparison.Ordinal);
        Assert.Equal("completed: 1 sent, 0 skipped, 0 errors, 0 failed; tests 1 passed, 0 failed", Summary(o));
        Assert.Equal("", e);
    }

    [Fact]
    public async Task A_csv_file_drives_the_url_and_both_engines()
    {
        var col = await FolderAsync("Col");
        await RequestAsync(col, "R1", Url("/echo?u={{user}}"), Js(Pass("yaapic.expect(yaapic.iterationData.get('user')).to.equal(yaapic.variables.get('user'));")));
        await RequestAsync(col, "R2", Url("/echo"), Lua("yaapic.test('t', function() yaapic.expect(yaapic.iteration_data.get('user')).to.equal(yaapic.variables.get('user')) end)"));
        Directory.CreateDirectory(_out);
        var csv = Path.Combine(_out, "users.csv");
        await File.WriteAllTextAsync(csv, "user\n\"smith, john\"\nbob\ncarol\n", Ct);

        var (code, o, _) = await RunAsync("Col", ["--data", csv, "--reporter", "json", "--output", Path.Combine(_out, "r.json")]);

        Assert.Equal(0, code);
        Assert.Contains("Iteration 3/3", o, StringComparison.Ordinal);
        Assert.StartsWith("completed: 6 sent, 0 skipped, 0 errors, 0 failed; tests 6 passed, 0 failed", Summary(o.Split("Report (json)")[0].TrimEnd('\n')), StringComparison.Ordinal);
        Assert.Contains(_server.Hits, h => h.StartsWith("/echo?u=smith,", StringComparison.Ordinal) && h.Contains("john", StringComparison.Ordinal));
        Assert.Contains("/echo?u=carol", _server.Hits);
        Assert.True(File.Exists(Path.Combine(_out, "r.json")));
    }

    [Fact]
    public async Task A_variable_set_by_one_request_reaches_the_next_and_the_environment_file_is_unchanged()
    {
        await EnvironmentAsync("Dev", new KeyValueEntry("base", "x"));
        var col = await FolderAsync("Col");
        await RequestAsync(col, "R1", Url("/echo"), Js("yaapic.environment.set('token', 'tok-4242');"));
        await RequestAsync(
            col, "R2", Url("/headers"), Js(Pass("yaapic.expect(yaapic.response.json()['X-Token']).to.equal('tok-4242');")), headers: [new KeyValueEntry("X-Token", "{{token}}")]);

        var (code, o, _) = await RunAsync("Col", ["--environment", "Dev"]);

        Assert.Equal(0, code);
        Assert.Equal("completed: 2 sent, 0 skipped, 0 errors, 0 failed; tests 1 passed, 0 failed", Summary(o));
    }

    [Fact]
    public async Task SetNextRequest_jumps_forward_and_an_unknown_name_fails_the_run()
    {
        var col = await FolderAsync("Col");
        await RequestAsync(col, "R1", Url("/echo"), Js("yaapic.execution.setNextRequest('R3');"));
        await RequestAsync(col, "R2", Url("/never"));
        await RequestAsync(col, "R3", Url("/echo"));

        var (code, o, _) = await RunAsync("Col");

        Assert.Equal(0, code);
        Assert.StartsWith("completed: 2 sent", Summary(o), StringComparison.Ordinal);
        Assert.DoesNotContain("R2", o, StringComparison.Ordinal);
        Assert.DoesNotContain("/never", _server.Hits);

        var bad = await FolderAsync("Bad");
        await RequestAsync(bad, "R1", Url("/echo"), Js("yaapic.execution.setNextRequest('Nope');"));
        var (code2, o2, e2) = await RunAsync("Bad");

        Assert.Equal(1, code2);
        Assert.StartsWith("failed:", Summary(o2), StringComparison.Ordinal);
        Assert.Equal("run error: setNextRequest: no request named 'Nope' in this run\n", e2);
    }

    [Fact]
    public async Task SkipRequest_in_a_folder_script_skips_the_request_without_sending_it()
    {
        var col = await FolderAsync("Col", pre: Js("if (yaapic.request.url.toString().includes('/skipme')) { yaapic.execution.skipRequest(); }"));
        await RequestAsync(col, "R1", Url("/one"));
        await RequestAsync(col, "R2", Url("/skipme"));

        var (code, o, _) = await RunAsync("Col");

        Assert.Equal(0, code);
        Assert.Contains("SKIP", o, StringComparison.Ordinal);
        Assert.Equal("completed: 1 sent, 1 skipped, 0 errors, 0 failed; tests 0 passed, 0 failed", Summary(o));
        Assert.Equal(["/one"], _server.Hits);
    }

    [Fact]
    public async Task Stop_on_failure_ends_the_run_after_a_failed_test()
    {
        var col = await FolderAsync("Col");
        await RequestAsync(col, "R1", Url("/echo"));
        await RequestAsync(col, "R2", Url("/echo"), Js("yaapic.test('bad', () => yaapic.expect(1).to.equal(2));"));
        await RequestAsync(col, "R3", Url("/never"));

        var (code, o, _) = await RunAsync("Col", ["--stop-on-failure"]);

        Assert.Equal(1, code);
        Assert.StartsWith("stoppedOnFailure: 2 sent", Summary(o), StringComparison.Ordinal);
        Assert.DoesNotContain("/never", _server.Hits);
    }

    [Fact]
    public async Task A_secret_comes_from_the_environment_variable_and_never_reaches_the_output_or_the_reports()
    {
        await EnvironmentAsync("Dev", new KeyValueEntry("password", "", true, true));
        var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes("alice:" + Password));
        var col = await FolderAsync("Col");
        await RequestAsync(
            col, "R1", Url("/headers"), Js(Pass($"yaapic.expect(yaapic.response.json()['Authorization']).to.equal('Basic {expected}');")),
            auth: RequestAuth.None with { Kind = AuthKind.Basic, Username = "alice", Password = "{{password}}" });

        var (_, _, warned) = await RunAsync("Col", ["--environment", "Dev"]);
        Assert.Equal("warning: secret variable 'password' has no value; set YAAPIC_VAR_password (yaapic-cli does not read the vault)\n", warned);

        var json = Path.Combine(_out, "r.json");
        var xml = Path.Combine(_out, "r.xml");
        var (code, o, e) = await RunAsync("Col", ["--environment", "Dev", "--reporter", "json", "--output", json], new() { ["YAAPIC_VAR_password"] = Password });
        var (code2, o2, _) = await RunAsync("Col", ["--environment", "Dev", "--reporter", "junit", "--output", xml], new() { ["YAAPIC_VAR_password"] = Password });

        Assert.Equal(0, code);
        Assert.Equal(0, code2);
        Assert.Equal("", e);
        Assert.Contains("tests 1 passed, 0 failed", o, StringComparison.Ordinal);
        foreach (var text in new[] { o, o2, await File.ReadAllTextAsync(json, Ct), await File.ReadAllTextAsync(xml, Ct) })
        {
            Assert.DoesNotContain(Password, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task OAuth2_client_credentials_pass_and_the_authorization_code_flow_reports_the_browser_message()
    {
        var oauth = OAuth2Settings.Default with { TokenUrl = _auth.BaseUrl + "/token", ClientId = AuthStubServer.ClientId, ClientSecret = "{{clientSecret}}" };
        var ok = await FolderAsync("Ok");
        await RequestAsync(
            ok, "R1", _auth.BaseUrl + "/api", auth: RequestAuth.None with { Kind = AuthKind.OAuth2, OAuth2 = oauth });
        var browser = await FolderAsync("Browser");
        await RequestAsync(
            browser, "R1", _auth.BaseUrl + "/api",
            auth: RequestAuth.None with
            {
                Kind = AuthKind.OAuth2,
                OAuth2 = oauth with { Grant = OAuth2Grant.AuthorizationCode, AuthorizationUrl = _auth.BaseUrl + "/authorize" },
            });

        var (code, o, _) = await RunAsync("Ok", env: new() { ["YAAPIC_VAR_clientSecret"] = AuthStubServer.ClientSecret });
        Assert.Equal(0, code);
        Assert.Equal("completed: 1 sent, 0 skipped, 0 errors, 0 failed; tests 0 passed, 0 failed", Summary(o));
        Assert.Equal(["client_credentials"], _auth.Grants);

        var (code2, o2, _) = await RunAsync("Browser", env: new() { ["YAAPIC_VAR_clientSecret"] = AuthStubServer.ClientSecret });
        Assert.Equal(1, code2);
        Assert.Contains("ERROR", o2, StringComparison.Ordinal);
        Assert.Contains("yaapic-cli cannot open a browser", o2, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delay_waits_between_two_requests()
    {
        var col = await FolderAsync("Col");
        await RequestAsync(col, "R1", Url("/echo"));
        await RequestAsync(col, "R2", Url("/echo"));

        var (code, _, _) = await RunAsync("Col", ["--delay", "300"]);

        Assert.Equal(0, code);
        var times = _server.HitTimes.ToArray();
        Assert.Equal(2, times.Length);
        Assert.True(times[1] - times[0] >= TimeSpan.FromMilliseconds(300), $"Gap was {times[1] - times[0]}.");
    }
}
