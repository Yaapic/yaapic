using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Secrets;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using TestResult = Yaapic.Domain.Scripting.TestResult;

namespace Yaapic.Core.Tests.Flows;

public class FlowScriptRunnerTests
{
    private static readonly FlowNode Node = FlowNode.Create(FlowNodeKind.Script, "check", 0, 0) with
    {
        Script = new ScriptBlock(ScriptLanguage.JavaScript, "x();"),
    };

    private static readonly FlowPayload Response = new(201, [new("X-Id", "7")], "{\"a\":1}", null, null);

    private sealed class FakeScopes : IRunScopeSource
    {
        public List<(Guid Id, IReadOnlyList<VariableChange> Changes)> Persisted { get; } = [];

        public VariableScopes GetScopes(Guid requestId) => new(new EnvironmentDefinition(Guid.NewGuid(), "e", [new("token", "s3cret")]), [], []);

        public IReadOnlyList<VariableScopeKind> GetWritableScopes(Guid requestId) => [VariableScopeKind.Environment, VariableScopeKind.Globals];

        public Task<IReadOnlyList<string>> PersistAsync(Guid requestId, IReadOnlyList<VariableChange> changes, CancellationToken ct)
        {
            Persisted.Add((requestId, changes));
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }

    private static ScriptRunResult Ok(ScriptInvocation i, IReadOnlyList<ConsoleEntry>? console = null, IReadOnlyList<TestResult>? tests = null) =>
        new(i.Phase, i.Origin, i.Block.Language, ScriptRunStatus.Succeeded, null, console ?? [], tests ?? [], TimeSpan.Zero);

    private static async Task<FlowScriptOutcome> RunAsync(
        Func<ScriptInvocation, ScriptRunResult> script,
        FlowPayload? input = null,
        RunVariableState? state = null,
        FakeScopes? scopes = null,
        bool persist = false,
        IReadOnlyList<KeyValueEntry>? flowVariables = null,
        CancellationToken? ct = null)
    {
        ScriptEngineRegistry registry = new();
        registry.Add(new FakeScriptEngine(script));
        var runner = new FlowScriptRunner(
            new RequestSender(new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Success(new HttpResponseData(200, "OK", [], [], TimeSpan.Zero, "http://a/"))))),
            registry,
            TimeProvider.System,
            scopes ?? new FakeScopes(),
            new FixedSecretRedactor(["s3cret"]));
        return await runner.RunAsync(Node, input ?? Response, state ?? new RunVariableState(), flowVariables ?? [], persist, null, ct ?? TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_script_sees_the_input_response_as_post_response()
    {
        ScriptInvocation? seen = null;

        var outcome = await RunAsync(i =>
        {
            seen = i;
            return Ok(i);
        });

        Assert.Null(outcome.Error);
        Assert.Equal(ScriptPhase.PostResponse, seen!.Phase);
        Assert.Equal(Strings.ScriptOriginFlow("check"), seen.Origin);
        var response = seen.Host.Response!;
        Assert.Equal(201, response.Code);
        Assert.Equal("7", Assert.Single(response.Headers).Value);
        Assert.Equal("{\"a\":1}", response.BodyText);
        Assert.Equal("GET", seen.Host.Request.Method);
        Assert.Equal("", seen.Host.Request.Url);
        Assert.Equal("check", seen.Host.Info.RequestName);
    }

    [Fact]
    public async Task An_empty_input_gives_no_response()
    {
        ScriptInvocation? seen = null;

        await RunAsync(
            i =>
            {
                seen = i;
                return Ok(i);
            },
            FlowPayload.Empty);

        Assert.Null(seen!.Host.Response);
    }

    [Fact]
    public async Task Flow_variables_are_visible_and_sets_return_locals()
    {
        string? replaced = null;
        string? read = null;

        var outcome = await RunAsync(
            i =>
            {
                replaced = i.Host.ReplaceIn("{{flowVar}}");
                i.Host.TryGetVariable(ScriptScope.Layered, "flowVar", out var v);
                read = v;
                i.Host.SetVariable(ScriptScope.Layered, "next", "2");
                return Ok(i);
            },
            flowVariables: [new("flowVar", "1")]);

        Assert.Equal("1", replaced);
        Assert.Equal("1", read);
        Assert.Equal([new KeyValueEntry("next", "2")], outcome.Locals);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Environment_sets_are_applied_and_persisted_only_when_asked(bool persist)
    {
        RunVariableState state = new();
        FakeScopes scopes = new();

        await RunAsync(
            i =>
            {
                i.Host.SetVariable(ScriptScope.Environment, "id", "9");
                return Ok(i);
            },
            state: state,
            scopes: scopes,
            persist: persist);

        Assert.False(state.IsEmpty);
        var env = state.Overlay(scopes.GetScopes(Guid.Empty), new IterationDataRow([])).Environment!;
        Assert.Contains(new KeyValueEntry("id", "9"), env.Variables);
        if (persist)
        {
            var (id, changes) = Assert.Single(scopes.Persisted);
            Assert.Equal(Guid.Empty, id);
            Assert.Equal("id", Assert.Single(changes).Name);
        }
        else
        {
            Assert.Empty(scopes.Persisted);
        }
    }

    [Fact]
    public async Task Tests_are_returned()
    {
        var outcome = await RunAsync(i => Ok(i, tests: [new TestResult("ok", true, null, TimeSpan.Zero, i.Origin)]));

        Assert.Equal("ok", Assert.Single(outcome.Tests).Name);
    }

    [Fact]
    public async Task A_throwing_script_gives_its_error()
    {
        var outcome = await RunAsync(i => new ScriptRunResult(i.Phase, i.Origin, i.Block.Language, ScriptRunStatus.Failed, new ScriptError("boom"), [], [], TimeSpan.Zero));

        Assert.Equal("boom", outcome.Error);
    }

    [Fact]
    public async Task A_cancelled_token_gives_the_canceled_text()
    {
        var outcome = await RunAsync(i => Ok(i), ct: new CancellationToken(canceled: true));

        Assert.Equal(ScriptRunStatus.Canceled, outcome.Run.Status);
        Assert.Equal(Strings.ScriptStatusCanceled, outcome.Error);
    }

    [Fact]
    public async Task Console_lines_redact_secret_values()
    {
        var outcome = await RunAsync(i =>
        {
            i.Host.TryGetVariable(ScriptScope.Layered, "token", out var token);
            return Ok(i, console: [new ConsoleEntry(DateTimeOffset.UtcNow, ConsoleLevel.Info, ConsoleSource.Script, $"token={token}")]);
        });

        Assert.Equal("token=••••", Assert.Single(outcome.Console).Message);
    }

    [Fact]
    public async Task Skip_request_is_a_post_response_error()
    {
        var outcome = await RunAsync(
            i =>
            {
                try
                {
                    i.Host.SkipRequest();
                    return Ok(i);
                }
                catch (InvalidOperationException ex)
                {
                    return new ScriptRunResult(i.Phase, i.Origin, i.Block.Language, ScriptRunStatus.Failed, new ScriptError(ex.Message), [], [], TimeSpan.Zero);
                }
            },
            FlowPayload.Empty);

        Assert.Equal(Strings.ScriptSkipRequestPostResponse, outcome.Error);
    }
}
