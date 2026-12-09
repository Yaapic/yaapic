using Yaapic.Core.Scripting;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Tests.Scripting;

public sealed class ScriptVariableNamesTests
{
    [Fact]
    public void Finds_the_literal_names_of_variables_set_calls_once()
    {
        const string source = """
            yaapic.variables.set("token", res.token);
            pm.variables.set('userId', 1);
            yaapic.variables.set("token", "again");
            yaapic.variables:set("lua", 2)
            yaapic.environment.set("env", 3);
            yaapic.variables.set(name, 4);
            """;

        Assert.Equal(["token", "userId", "lua"], ScriptVariableNames.FindSets(source));
        Assert.Empty(ScriptVariableNames.FindSets(null));
    }

    [Theory]
    [InlineData("const t = yaapic.variables.get(\"to", true, "to")]
    [InlineData("pm.environment.has('", true, "")]
    [InlineData("local v = yaapic.iteration_data.get(\"x", true, "x")]
    [InlineData("yaapic.variables.get(\"token\")", false, "")]
    [InlineData("console.log(\"to", false, "")]
    public void Finds_the_name_being_typed_in_a_variable_call(string before, bool found, string prefix)
    {
        Assert.Equal(found, ScriptVariableNames.TryGetNamePrefix("first line\n" + before, out var typed));
        Assert.Equal(prefix, typed);
    }

    [Theory]
    [InlineData("token", "token")]
    [InlineData("  token ", "token")]
    [InlineData("{{token}}", "token")]
    [InlineData("{{ my var }}", "my var")]
    [InlineData("{{}}", "{{}}")]
    [InlineData(null, "")]
    public void Flow_variable_names_drop_spaces_and_reference_braces(string? typed, string expected) =>
        Assert.Equal(expected, FlowVariableNames.Normalize(typed));
}
