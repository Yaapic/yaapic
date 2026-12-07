using Yaapic.Core.Http;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Scripting;

public class ScriptedSendLocalsTests
{
    private static readonly ScriptBlock Code = new(ScriptLanguage.JavaScript, "x();");

    private static ScriptRunResult Ok(ScriptInvocation i) => ScriptRunResult.Skipped(i.Phase, i.Origin, i.Block.Language);

    private static async Task<ScriptedSendReport> SendAsync(Func<ScriptInvocation, ScriptRunResult> script, ScriptSet? set = null, bool hasEnvironment = false)
    {
        FakeHttpTransport transport = new((_, _) => Task.FromResult(SendResult.Success(new HttpResponseData(200, "OK", [], [], TimeSpan.Zero, "http://a/"))));
        ScriptEngineRegistry registry = new();
        registry.Add(new FakeScriptEngine(script));
        var sender = new ScriptedRequestSender(new RequestSender(transport), registry, TimeProvider.System);
        var scopes = new VariableScopes(hasEnvironment ? EnvironmentDefinition.Create("e") : null, [], []);
        var request = HttpRequestDefinition.Create("r") with { Url = "http://a/" };
        var chain = new ScriptChain([new ScriptStep("r", set ?? new ScriptSet(Code, Code))]);
        return await sender.SendAsync(new ScriptedSendInput(request, scopes, chain, hasEnvironment, false), CancellationToken.None);
    }

    private static (string, string)[] Pairs(ScriptedSendReport report) => [.. report.Locals.Select(l => (l.Key, l.Value))];

    [Fact]
    public async Task Pre_and_post_sets_give_both_locals_in_order()
    {
        var report = await SendAsync(i =>
        {
            i.Host.SetVariable(ScriptScope.Local, i.Phase == ScriptPhase.PreRequest ? "a" : "b", "1");
            return Ok(i);
        });

        Assert.Equal([("a", "1"), ("b", "1")], Pairs(report));
    }

    [Fact]
    public async Task Setting_a_name_twice_keeps_the_last_value_at_its_first_place()
    {
        var report = await SendAsync(i =>
        {
            if (i.Phase == ScriptPhase.PreRequest)
            {
                i.Host.SetVariable(ScriptScope.Local, "a", "1");
                i.Host.SetVariable(ScriptScope.Local, "b", "2");
            }
            else
            {
                i.Host.SetVariable(ScriptScope.Layered, "a", "3");
            }

            return Ok(i);
        });

        Assert.Equal([("a", "3"), ("b", "2")], Pairs(report));
    }

    [Fact]
    public async Task Unset_removes_the_local()
    {
        var report = await SendAsync(i =>
        {
            if (i.Phase == ScriptPhase.PreRequest)
            {
                i.Host.SetVariable(ScriptScope.Local, "a", "1");
                i.Host.SetVariable(ScriptScope.Local, "b", "2");
            }
            else
            {
                i.Host.UnsetVariable(ScriptScope.Local, "a");
            }

            return Ok(i);
        });

        Assert.Equal([("b", "2")], Pairs(report));
    }

    [Fact]
    public async Task A_script_error_gives_no_locals()
    {
        var report = await SendAsync(
            i =>
            {
                i.Host.SetVariable(ScriptScope.Local, "a", "1");
                return new ScriptRunResult(i.Phase, i.Origin, i.Block.Language, ScriptRunStatus.Failed, new ScriptError("boom"), [], [], TimeSpan.Zero);
            },
            ScriptSet.Empty with { PreRequest = Code });

        Assert.NotNull(report.AbortedBy);
        Assert.Empty(report.Locals);
    }

    [Fact]
    public async Task A_skip_after_a_set_keeps_the_local()
    {
        var report = await SendAsync(
            i =>
            {
                i.Host.SetVariable(ScriptScope.Local, "a", "1");
                i.Host.SkipRequest();
                return Ok(i);
            },
            ScriptSet.Empty with { PreRequest = Code });

        Assert.True(report.Skipped);
        Assert.Equal([("a", "1")], Pairs(report));
    }

    [Fact]
    public async Task Environment_changes_go_to_changes_not_locals()
    {
        var report = await SendAsync(
            i =>
            {
                i.Host.SetVariable(ScriptScope.Environment, "e", "1");
                i.Host.SetVariable(ScriptScope.Local, "l", "2");
                return Ok(i);
            },
            ScriptSet.Empty with { PreRequest = Code },
            hasEnvironment: true);

        Assert.Equal([("l", "2")], Pairs(report));
        Assert.Equal("e", Assert.Single(report.Changes).Name);
    }
}
