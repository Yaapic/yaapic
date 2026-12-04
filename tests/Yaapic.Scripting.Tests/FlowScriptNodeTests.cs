using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;
using Yaapic.Scripting.Lua;
using Yaapic.Scripting.QuickJs;
using Yaapic.TestDoubles;

namespace Yaapic.Scripting.Tests;

/// <summary>A flow <c>script</c> node, end to end through the real engines and <see cref="FlowScriptRunner"/>.</summary>
public sealed class FlowScriptNodeTests
{
    private static async Task<FlowScriptOutcome> RunAsync(ScriptLanguage language, string code)
    {
        ScriptEngineRegistry registry = new();
        registry.Add(new QuickJsEngine());
        registry.Add(new LuaEngine());
        var runner = new FlowScriptRunner(
            new RequestSender(new FakeHttpTransport((_, _) => throw new InvalidOperationException("no send expected"))),
            registry,
            TimeProvider.System,
            new StaticRunScopeSource([], null, []));
        var node = FlowNode.Create(FlowNodeKind.Script, "check", 0, 0) with { Script = new ScriptBlock(language, code) };
        var input = new FlowPayload(200, [], """{"id":7}""", null, null);
        return await runner.RunAsync(node, input, new RunVariableState(), [new("flowVar", "1")], false, null, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_JavaScript_node_reads_the_payload_and_flow_variables()
    {
        var outcome = await RunAsync(
            ScriptLanguage.JavaScript,
            "yaapic.test('id', () => yaapic.expect(yaapic.response.json().id).to.equal(7)); yaapic.variables.set('next', yaapic.variables.get('flowVar') + '2');");

        Assert.Null(outcome.Error);
        Assert.True(Assert.Single(outcome.Tests).Passed);
        Assert.Contains(outcome.Locals, l => l.Key == "next" && l.Value == "12");
    }

    [Fact]
    public async Task A_Lua_node_reads_the_payload_and_flow_variables()
    {
        var outcome = await RunAsync(
            ScriptLanguage.Lua,
            "yaapic.test('id', function() yaapic.expect(yaapic.response.json().id).to.equal(7) end) yaapic.variables.set('next', yaapic.variables.get('flowVar') .. '2')");

        Assert.Null(outcome.Error);
        Assert.True(Assert.Single(outcome.Tests).Passed);
        Assert.Contains(outcome.Locals, l => l.Key == "next" && l.Value == "12");
    }
}
