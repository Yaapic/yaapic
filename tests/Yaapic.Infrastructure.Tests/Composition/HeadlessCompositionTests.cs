using Yaapic.Composition;
using Yaapic.Core.Runner;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Tests.EndToEnd;
using Yaapic.Scripting.Lua;
using Yaapic.Scripting.QuickJs;

namespace Yaapic.Infrastructure.Tests.Composition;

/// <summary>The headless runner services against a loopback server, real engines and real workspace files.</summary>
public sealed class HeadlessCompositionTests : IDisposable
{
    private readonly LoopbackServer _server = new();
    private readonly ScriptedShellFixture _fx = new();

    public void Dispose()
    {
        _server.Dispose();
        _fx.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static KeyValueEntry Secret(string key, string value) => new(key, value, true, true);

    private HeadlessRunServices Services(params KeyValueEntry[] overrides) =>
        HeadlessComposition.Create(_fx.Root, overrides, [new QuickJsEngine(), new LuaEngine()]);

    private static async Task<(IReadOnlyList<CollectionNode> Roots, RunPlan Plan)> PlanAsync(HeadlessRunServices services, params RunItem[] extra)
    {
        var roots = await services.Collections.LoadTreeAsync(Ct);
        var folder = roots.Single(r => r.Name == "Run");
        return (roots, new RunPlan("Run", [.. extra, .. RunPlanBuilder.ListRequests(folder)], RunOptions.Default, []));
    }

    private static async Task<RunResult> RunAsync(HeadlessRunServices services, bool withEnvironment, params RunItem[] extra)
    {
        var (roots, plan) = await PlanAsync(services, extra);
        var environment = withEnvironment ? (await services.Environments.ListAsync(Ct)).Single(e => e.Name == "local") : null;
        return await services.CreateRunner(roots, environment, []).RunAsync(plan, null, Ct);
    }

    private static RunRequestResult[] Rows(RunResult result) => [.. result.Iterations.SelectMany(i => i.Requests)];

    private Dictionary<string, byte[]> Snapshot() =>
        Directory.EnumerateFileSystemEntries(_fx.Root, "*", SearchOption.AllDirectories)
            .ToDictionary(p => p, p => File.Exists(p) ? File.ReadAllBytes(p) : []);

    private void WriteTwoRequests()
    {
        _fx.WriteEnvironment("local", ("baseUrl", _server.BaseUrl));
        _fx.WriteFolder("run", "Run");
        _fx.WriteRequest("run", "R1", "{{baseUrl}}/echo");
        _fx.WriteRequest("run", "R2", "{{baseUrl}}/echo");
    }

    [Fact]
    public async Task TwoRequestsOfAnEnvironmentPass()
    {
        WriteTwoRequests();
        using var services = Services();

        var result = await RunAsync(services, withEnvironment: true);

        Assert.All(Rows(result), r => Assert.Equal(RunRequestOutcome.Passed, r.Outcome));
        Assert.Equal(2, Rows(result).Length);
    }

    [Fact]
    public async Task AnOverrideReachesTheServerAndIsMaskedInTheConsole()
    {
        WriteTwoRequests();
        _fx.WriteRequest("run", "R0", _server.BaseUrl + "/headers", headers: ("X-Token", "{{token}}"),
            post: "yaapic.test('echoed', () => yaapic.expect(yaapic.response.json()['X-Token']).to.equal('s3cret-value'));\nconsole.log(yaapic.environment.get('token'));");
        using var services = Services(Secret("token", "s3cret-value"));

        var result = await RunAsync(services, withEnvironment: true);

        var r0 = Rows(result).Single(r => r.Name == "R0");
        Assert.Equal(RunRequestOutcome.Passed, r0.Outcome);
        Assert.Equal(["••••"], r0.Console.Where(c => c.Source == ConsoleSource.Script).Select(c => c.Message));
    }

    [Fact]
    public async Task ScriptWritesAreSeenByTheNextRequestButNeverReachTheWorkspace()
    {
        _fx.WriteEnvironment("local", ("baseUrl", _server.BaseUrl));
        _fx.WriteFolder("run", "Run");
        _fx.WriteRequest("run", "R1", "{{baseUrl}}/echo", post: "yaapic.environment.set('seen', 'yes-4242');");
        _fx.WriteRequest("run", "R2", "{{baseUrl}}/echo?v={{seen}}");
        var before = Snapshot();
        using var services = Services();

        await RunAsync(services, withEnvironment: true);

        Assert.Contains("/echo?v=yes-4242", _server.Hits);
        var after = Snapshot();
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        Assert.All(before, p => Assert.Equal(p.Value, after[p.Key]));
        Assert.False(Directory.Exists(Path.Combine(_fx.Root, ".yaapic")));
    }

    [Fact]
    public async Task AnOverrideAloneStandsInForTheEnvironment()
    {
        _fx.WriteFolder("run", "Run");
        _fx.WriteRequest("run", "R1", "{{baseUrl}}/echo");
        _fx.WriteRequest("run", "R2", "{{baseUrl}}/echo");
        using var services = Services(Secret("baseUrl", _server.BaseUrl));

        var result = await RunAsync(services, withEnvironment: false);

        Assert.All(Rows(result), r => Assert.Equal(RunRequestOutcome.Passed, r.Outcome));
    }

    [Fact]
    public async Task AuthorizationCodeFailsTheRequestWithoutStoppingTheRun()
    {
        WriteTwoRequests();
        var oauth = HttpRequestDefinition.Create("OAuth") with
        {
            Url = _server.BaseUrl + "/echo",
            Auth = RequestAuth.None with
            {
                Kind = AuthKind.OAuth2,
                OAuth2 = OAuth2Settings.Default with
                {
                    Grant = OAuth2Grant.AuthorizationCode,
                    AuthorizationUrl = _server.BaseUrl + "/authorize",
                    TokenUrl = _server.BaseUrl + "/token",
                    ClientId = "client",
                    RedirectUri = $"http://127.0.0.1:{TestPorts.Next()}/callback",
                },
            },
        };
        using var services = Services();

        var result = await RunAsync(services, withEnvironment: true, new RunItem(oauth, "Run"));

        var rows = Rows(result);
        Assert.Equal(RunRequestOutcome.Error, rows[0].Outcome);
        Assert.Contains("yaapic-cli cannot open a browser", rows[0].Error, StringComparison.Ordinal);
        Assert.Equal([RunRequestOutcome.Passed, RunRequestOutcome.Passed], rows.Skip(1).Select(r => r.Outcome));
    }

    [Fact]
    public void DisposeTwiceDoesNotThrow()
    {
        var services = Services();

        services.Dispose();
        services.Dispose();
    }

    [Fact]
    public void ABlankRootIsRejected() =>
        Assert.Throws<ArgumentException>(() => HeadlessComposition.Create(" ", []));
}
