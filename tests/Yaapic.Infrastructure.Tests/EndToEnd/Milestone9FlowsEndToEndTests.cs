using System.Text;
using System.Text.Json;
using System.Xml;
using Yaapic.Core.Import;
using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Secrets;
using Yaapic.Localization;
using Yaapic.ViewModels.Flows;
using Yaapic.ViewModels.Shell;
using static Yaapic.Infrastructure.Tests.EndToEnd.FlowSamples;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>
/// Flows end to end: loopback server, shell view model, real QuickJS and Lua engines, real files and stores (ADR 0031, 0032, 0037).
/// The natives come from <c>native/Build-Natives.ps1</c>; a missing library fails the tests instead of skipping them.
/// <c>yaapic-cli flow</c> is covered in <c>Yaapic.Cli.Tests</c>.
/// </summary>
[Collection(FlowsCollection.Name)]
public sealed class Milestone9FlowsEndToEndTests : IDisposable
{
    private const string Secret = "sk-flow-Secret-4711";

    private readonly LoopbackServer _server = new();
    private readonly ScriptedShellFixture _fx = new();
    private readonly Writer _writer;

    public Milestone9FlowsEndToEndTests() => _writer = new Writer(_fx.Root);

    public void Dispose()
    {
        _server.Dispose();
        _fx.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Url(string path) => _server.BaseUrl + path;

    private Task<Guid> RequestAsync(string name, string path, ScriptBlock? post = null, params KeyValueEntry[] headers) =>
        _writer.RequestAsync(HttpRequestDefinition.Create(name) with
        {
            Url = path.StartsWith("http", StringComparison.Ordinal) ? path : Url(path),
            Headers = headers,
            Scripts = new ScriptSet(ScriptBlock.Empty, post ?? ScriptBlock.Empty),
        }, Ct);

    // Saves the flows, composes a shell, selects the flow named `select` and runs it.
    private async Task<(ShellViewModel Shell, FlowsViewModel Flows)> RunAsync(string select, bool withLua = false, Action<ShellViewModel>? beforeRun = null, params FlowDefinition[] flows)
    {
        foreach (var flow in flows)
        {
            await _writer.FlowAsync(flow, Ct);
        }

        var shell = await _fx.NewShellAsync(withLua: withLua);
        beforeRun?.Invoke(shell);
        var vm = await OpenAsync(shell, select);
        await vm.RunCommand.ExecuteAsync(null);
        return (shell, vm);
    }

    private static async Task<FlowsViewModel> OpenAsync(ShellViewModel shell, string name)
    {
        await shell.RequestFlowsAsync();
        var vm = shell.Flows!;
        Assert.True(await vm.SelectAsync(vm.Flows.Single(f => f.Name == name)));
        return vm;
    }

    private static string[] Names(FlowsViewModel vm) => [.. vm.Steps.Select(s => s.NodeName)];

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(50, Ct);
        }

        Assert.True(condition(), "The condition was not met in time.");
    }

    [Fact]
    public async Task ALoginTokenFlowsIntoTheNextRequestAndTheAssertPasses()
    {
        var login = await _writer.RequestAsync(LoginRequest(_server.BaseUrl), Ct);
        var use = await _writer.RequestAsync(UseTokenRequest(_server.BaseUrl), Ct);

        var (_, vm) = await RunAsync("Auth", flows: LoginAndUse("Auth", login, use));

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(["Start", "Login", "Take token", "Use token", "Header", "End"], Names(vm));
        Assert.All(vm.Result.Steps, s => Assert.Equal(FlowStepOutcome.Passed, s.Outcome));
        Assert.True(Assert.Single(vm.Result.Steps.Single(s => s.NodeName == "Header").Tests).Passed);
        Assert.Equal(["/graphql", "/echo"], _server.Hits);
        Assert.Contains("token", vm.Result.VariableNames);
    }

    [Theory]
    [InlineData(500, FlowPorts.True, "Server error")]
    [InlineData(200, FlowPorts.False, "Fine")]
    public async Task AConditionRoutesOnTheStatus(int status, string port, string endName)
    {
        var call = await RequestAsync("Call", "/status/" + status);
        var start = Node(FlowNodeKind.Start, "Start");
        var request = Call("Call", call);
        var condition = Node(FlowNodeKind.Condition, "Failing?", n => n with { Checks = [new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, "500")] });
        var bad = Node(FlowNodeKind.End, "Server error");
        var fine = Node(FlowNodeKind.End, "Fine");
        var flow = FlowDefinition.Create("Branch") with
        {
            Nodes = [start, request, condition, bad, fine],
            Edges = [Edge(start, FlowPorts.Out, request), Edge(request, FlowPorts.Out, condition), Edge(condition, FlowPorts.True, bad), Edge(condition, FlowPorts.False, fine)],
        };

        var (_, vm) = await RunAsync("Branch", flows: flow);

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(["Start", "Call", "Failing?", endName], Names(vm));
        Assert.Equal(port, vm.Result.Steps[2].Port);
    }

    [Fact]
    public async Task AForEachCallsARequestPerItemThenLeavesThroughDoneOnce()
    {
        var list = await RequestAsync("List", "/json");
        var each = await RequestAsync("Each", "/echo?i={{item}}");
        var start = Node(FlowNodeKind.Start, "Start");
        var fetch = Call("List", list);
        var loop = Node(FlowNodeKind.ForEach, "Each item", n => n with { ForEach = new FlowForEach(FlowValueSources.Body, "items") });
        var one = Call("Each", each);
        var done = Node(FlowNodeKind.End, "Done");
        var flow = FlowDefinition.Create("Loop") with
        {
            Nodes = [start, fetch, loop, one, done],
            Edges = [Edge(start, FlowPorts.Out, fetch), Edge(fetch, FlowPorts.Out, loop), Edge(loop, FlowPorts.Item, one), Edge(loop, FlowPorts.Done, done)],
        };

        var (_, vm) = await RunAsync("Loop", flows: flow);

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(["/json", "/echo?i=1", "/echo?i=2", "/echo?i=3"], _server.Hits);
        Assert.Equal(["Start", "List", "Each item", "Each", "Each", "Each", "Done"], Names(vm));
        Assert.Single(vm.Steps, s => s.NodeName == "Done");
    }

    [Fact]
    public async Task AJavaScriptAndALuaNodeSetLocalVariablesTheNextRequestUses()
    {
        var call = await RequestAsync("Call", "/echo?a={{a}}&b={{b}}");
        var js = Node(FlowNodeKind.Script, "JS", n => n with
        {
            Script = new ScriptBlock(ScriptLanguage.JavaScript, "yaapic.variables.set('a', 'js1'); yaapic.test('js ran', () => yaapic.expect(1).to.equal(1));"),
        });
        var lua = Node(FlowNodeKind.Script, "Lua", n => n with
        {
            Script = new ScriptBlock(ScriptLanguage.Lua, "yaapic.variables.set('b', 'lua2') yaapic.test('lua ran', function() yaapic.expect(2).to.equal(2) end)"),
        });
        var flow = Chain("Scripts", Node(FlowNodeKind.Start, "Start"), js, lua, Call("Call", call), Node(FlowNodeKind.End, "End"));

        var (_, vm) = await RunAsync("Scripts", withLua: true, flows: flow);

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(["/echo?a=js1&b=lua2"], _server.Hits);
        Assert.Equal(["js ran"], vm.Result.Steps.Single(s => s.NodeName == "JS").Tests.Select(t => t.Name));
        Assert.Equal(["lua ran"], vm.Result.Steps.Single(s => s.NodeName == "Lua").Tests.Select(t => t.Name));
        Assert.All(vm.Result.Steps.SelectMany(s => s.Tests), t => Assert.True(t.Passed));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARequestScriptSetsAnEnvironmentVariableKeptOnDiskOnlyWhenAsked(bool keep)
    {
        _fx.WriteEnvironment("Dev");
        var first = await RequestAsync("First", "/status/200", new ScriptBlock(ScriptLanguage.JavaScript, "yaapic.environment.set('token', 'tok-4242');"));
        var second = await RequestAsync("Second", "/echo?t={{token}}");
        var flow = Chain("Env", Node(FlowNodeKind.Start, "Start"), Call("First", first), Call("Second", second), Node(FlowNodeKind.End, "End"));
        var file = _fx.PathOf("environments", "dev.env.yaml");
        var before = await File.ReadAllTextAsync(file, Ct);
        await _writer.FlowAsync(flow, Ct);
        var shell = await _fx.NewShellAsync();
        shell.Environments.ActiveEnvironment = shell.Environments.Environments.Single(e => e.Name == "Dev");
        var vm = await OpenAsync(shell, "Env");
        vm.KeepVariableValues = keep;

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(["/status/200", "/echo?t=tok-4242"], _server.Hits);
        var after = await File.ReadAllTextAsync(file, Ct);
        if (keep)
        {
            Assert.Contains("tok-4242", after, StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal(before, after);
        }
    }

    [Fact]
    public async Task ARequestErrorFollowsTheErrorPortOrFailsTheRunWhenUnrouted()
    {
        var down = await RequestAsync("Down", $"http://127.0.0.1:{TestPorts.Next()}/x");
        var start = Node(FlowNodeKind.Start, "Start");
        var call = Call("Down", down);
        var handled = Node(FlowNodeKind.End, "Handled");
        var routed = FlowDefinition.Create("Routed") with
        {
            Nodes = [start, call, handled],
            Edges = [Edge(start, FlowPorts.Out, call), Edge(call, FlowPorts.Error, handled)],
        };
        var unrouted = Chain("Unrouted", Node(FlowNodeKind.Start, "Start"), Call("Down", down), Node(FlowNodeKind.End, "End"));
        await _writer.FlowAsync(routed, Ct);
        await _writer.FlowAsync(unrouted, Ct);
        var shell = await _fx.NewShellAsync();

        var vm = await OpenAsync(shell, "Routed");
        await vm.RunCommand.ExecuteAsync(null);
        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(["Start", "Down", "Handled"], Names(vm));
        Assert.Equal(FlowStepOutcome.Error, vm.Result.Steps[1].Outcome);
        Assert.Equal(FlowPorts.Error, vm.Result.Steps[1].Port);

        await OpenAsync(shell, "Unrouted");
        await vm.RunCommand.ExecuteAsync(null);
        Assert.Equal(RunStatus.Failed, vm.Result!.Status);
        Assert.NotNull(vm.Result.Error);
        Assert.Equal(["Start", "Down"], Names(vm));
        Assert.Null(vm.Result.Steps[1].Port);
    }

    [Fact]
    public async Task ARetryLoopStopsAtTheStepGuard()
    {
        // The loop (condition false -> set variable -> condition) sends nothing: 10000 loopback round trips would only slow the test down.
        var call = await RequestAsync("Call", "/status/200");
        var start = Node(FlowNodeKind.Start, "Start");
        var request = Call("Call", call);
        var set = Set("Retry", "tries", FlowValueSources.Text, "again");
        var condition = Node(FlowNodeKind.Condition, "Done?", n => n with { Checks = [new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, "201")] });
        var end = Node(FlowNodeKind.End, "End");
        var flow = FlowDefinition.Create("Retry") with
        {
            Nodes = [start, request, set, condition, end],
            Edges =
            [
                Edge(start, FlowPorts.Out, request), Edge(request, FlowPorts.Out, condition),
                Edge(condition, FlowPorts.False, set), Edge(set, FlowPorts.Out, condition), Edge(condition, FlowPorts.True, end),
            ],
        };

        var (_, vm) = await RunAsync("Retry", flows: flow);

        Assert.Equal(RunStatus.Failed, vm.Result!.Status);
        Assert.Equal(Strings.FlowStepGuard, vm.Result.Error);
        Assert.Equal(10_000, vm.Result.Steps.Count);
        Assert.Single(_server.Hits);
    }

    [Fact]
    public async Task StopCancelsARequestInFlight()
    {
        var slow = await RequestAsync("Slow", "/delay/2000");
        await _writer.FlowAsync(Chain("Slow", Node(FlowNodeKind.Start, "Start"), Call("Slow", slow), Node(FlowNodeKind.End, "End")), Ct);
        var shell = await _fx.NewShellAsync();
        var vm = await OpenAsync(shell, "Slow");

        var run = vm.RunCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => _server.Hits.Contains("/delay/2000"));
        vm.StopCommand.Execute(null);
        await run;

        Assert.Equal(RunStatus.Canceled, vm.Result!.Status);
        Assert.False(vm.IsRunning);
    }

    [Fact]
    public async Task TheReportsParseAndNeverContainAResolvedSecret()
    {
        var call = await RequestAsync(
            "Call", "/echo", new ScriptBlock(ScriptLanguage.JavaScript, "console.log('key=' + yaapic.variables.get('apiKey')); yaapic.test('ok', () => {});"),
            new KeyValueEntry("X-Key", "{{apiKey}}"));
        await _writer.FlowAsync(Chain("Report", Node(FlowNodeKind.Start, "Start"), Call("Call", call), Node(FlowNodeKind.End, "End")), Ct);
        var shell = await _fx.NewShellAsync(protectors: new PassphraseKeyProtectorFactory(100_000));
        await SetUpVaultAsync(shell);
        await AddSecretEnvironmentAsync(shell);
        _fx.Dialogs.SaveFileAnswer = true;
        var vm = await OpenAsync(shell, "Report");
        await vm.RunCommand.ExecuteAsync(null);

        await vm.ExportJsonCommand.ExecuteAsync(null);
        await vm.ExportJUnitCommand.ExecuteAsync(null);

        var saved = _fx.Dialogs.SavedFiles;
        Assert.Equal(2, saved.Count);
        var json = Encoding.UTF8.GetString(saved[0].Content);
        var xml = Encoding.UTF8.GetString(saved[1].Content);
        Assert.NotNull(DataNodeJson.Parse(json));
        using (var reader = XmlReader.Create(new StringReader(xml)))
        {
            while (reader.Read())
            {
            }
        }

        Assert.DoesNotContain(Secret, json, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, xml, StringComparison.Ordinal);
        Assert.Contains("Call", json, StringComparison.Ordinal);
        Assert.Contains("Call", xml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FlowSendsDoNotReachTheHistory()
    {
        var call = await RequestAsync("Call", "/echo");
        var (shell, vm) = await RunAsync("History", flows: Chain("History", Node(FlowNodeKind.Start, "Start"), Call("Call", call), Node(FlowNodeKind.End, "End")));

        await shell.History.RefreshAsync();

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Single(_server.Hits);
        Assert.Empty(shell.History.Groups);
    }

    [Fact]
    public async Task ASubFlowRunsNestedStepsExportsThemAndBreaksWhenItsFlowIsDeleted()
    {
        var login = await _writer.RequestAsync(LoginRequest(_server.BaseUrl, "tok-{{user}}"), Ct);
        var use = await _writer.RequestAsync(UseTokenRequest(_server.BaseUrl, "authToken"), Ct);
        var sub = LoginSubFlow(login);
        var caller = Caller(sub.Id, use);
        await _writer.FlowAsync(sub, Ct);
        await _writer.FlowAsync(caller, Ct);
        var shell = await _fx.NewShellAsync();
        _fx.Dialogs.SaveFileAnswer = true;
        var vm = await OpenAsync(shell, "Caller");

        await vm.RunCommand.ExecuteAsync(null);

        Assert.Equal(RunStatus.Completed, vm.Result!.Status);
        Assert.Equal(["/graphql", "/echo"], _server.Hits);
        var steps = vm.Result.Steps;
        var call = steps.Single(s => s.NodeName == "Log in");
        Assert.Equal(sub.Id, call.CalledFlowId);
        Assert.Equal(["Login", "Take token"], steps.Where(s => s.ParentIndex == call.Index).Select(s => s.NodeName).Where(n => n != "Start" && n != "End"));
        Assert.All(steps.Where(s => s.ParentIndex is not null), s => Assert.Equal(call.Index, s.ParentIndex));
        Assert.Contains("authToken", vm.Result.VariableNames);

        await vm.ExportJsonCommand.ExecuteAsync(null);
        using var report = JsonDocument.Parse(_fx.Dialogs.SavedFiles[0].Content);
        var reported = report.RootElement.GetProperty("steps").EnumerateArray().ToList();
        Assert.Contains(reported, s => s.TryGetProperty("parent", out var p) && p.GetInt32() == call.Index);
        Assert.Contains(reported, s => s.TryGetProperty("subFlow", out var f) && f.GetProperty("name").GetString() == "Login");

        await _writer.DeleteFlowAsync(sub.Id, Ct);
        await vm.RefreshCommand.ExecuteAsync(null);
        await OpenAsync(shell, "Caller");

        Assert.Contains(vm.Issues.Issues, i => i.Severity == FlowIssueSeverity.Error && i.Text == Strings.FlowsIssueFlowNotFound("Log in"));
        Assert.False(vm.RunCommand.CanExecute(null));
    }

    private static async Task SetUpVaultAsync(ShellViewModel shell)
    {
        var vault = shell.Vault;
        vault.SelectedProtector = vault.Protectors.Single(p => p.Id == "passphrase");
        vault.Passphrase = "correct horse battery";
        vault.ConfirmPassphrase = "correct horse battery";
        await vault.SetupCommand.ExecuteAsync(null);
        Assert.Equal(Yaapic.Core.Secrets.VaultState.Unlocked, vault.State);
    }

    private static async Task AddSecretEnvironmentAsync(ShellViewModel shell)
    {
        shell.Environments.AddCommand.Execute(null);
        var env = shell.Environments.EditedEnvironment!;
        env.Name = "Prod";
        var row = env.Variables.Rows[^1];
        row.Key = "apiKey";
        row.Value = Secret;
        row.ToggleSecretCommand.Execute(null);
        Assert.True(row.IsSecret);
        await shell.Environments.SaveCommand.ExecuteAsync(env);
        shell.Environments.ActiveEnvironment = env;
    }
}

/// <summary>Runs the flow tests and the thread-counting scripting tests alone, one after the other: the flow tests spawn many threads and tasks, which the thread-count assertion of the scripting tests notices.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class FlowsCollection
{
    /// <summary>The collection name.</summary>
    public const string Name = "Flows end to end";
}
