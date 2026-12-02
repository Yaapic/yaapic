using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests;

public class VariableOverridesTests
{
    static KeyValuePair<string, string?> Kv(string k, string? v) => new(k, v);

    [Fact]
    public void FromEnvironment_filters_by_case_sensitive_prefix_and_non_empty_rest()
    {
        var r = VariableOverrides.FromEnvironment([Kv("yaapic_var_x", "1"), Kv("YAAPIC_VAR_", "2"), Kv("OTHER", "3"), Kv("YAAPIC_VAR_a", "4")]);
        var e = Assert.Single(r);
        Assert.Equal(new KeyValueEntry("a", "4", true, true), e);
    }

    [Fact]
    public void FromEnvironment_maps_null_to_empty_sorts_and_last_duplicate_wins()
    {
        var r = VariableOverrides.FromEnvironment([Kv("YAAPIC_VAR_b", null), Kv("YAAPIC_VAR_a", "1"), Kv("YAAPIC_VAR_a", "2")]);
        Assert.Equal(["a", "b"], r.Select(x => x.Key));
        Assert.Equal(["2", ""], r.Select(x => x.Value));
        Assert.All(r, x => Assert.True(x.IsSecret && x.Enabled));
    }

    [Fact]
    public void Apply_without_overrides_returns_same_instance()
    {
        var env = EnvironmentDefinition.Create("e");
        Assert.Same(env, VariableOverrides.Apply(env, []));
        Assert.Null(VariableOverrides.Apply(null, []));
    }

    [Fact]
    public void Apply_with_null_environment_creates_one()
    {
        var o = new KeyValueEntry("a", "v", true, true);
        var env = VariableOverrides.Apply(null, [o]);
        Assert.NotNull(env);
        Assert.Equal([o], env.Variables);
    }

    [Fact]
    public void Apply_replaces_enables_appends_and_keeps_order()
    {
        var env = EnvironmentDefinition.Create("e") with { Variables = [new("a", "1"), new("b", "2", false), new("c", "3")] };
        var r = VariableOverrides.Apply(env, [new("b", "B", true, true), new("z", "Z", true, true), new("a", "A", true, true)])!;
        Assert.Equal(["a", "b", "c", "z"], r.Variables.Select(x => x.Key));
        Assert.Equal(["A", "B", "3", "Z"], r.Variables.Select(x => x.Value));
        Assert.True(r.Variables[1].Enabled);
        Assert.True(r.Variables[0].IsSecret);
        Assert.False(r.Variables[2].IsSecret);
    }

    [Fact]
    public void Override_beats_collection_and_globals_but_not_data()
    {
        var env = VariableOverrides.Apply(null, [new("a", "ovr", true, true)]);
        var scopes = new VariableScopes(env, [new("a", "col")], [new("a", "glob")]);
        Assert.True(scopes.TryResolve("a", out var v, out var k, out var secret));
        Assert.Equal("ovr", v);
        Assert.Equal(VariableScopeKind.Environment, k);
        Assert.True(secret);

        var withData = scopes with { Data = [new("a", "data")] };
        Assert.True(withData.TryResolve("a", out v, out k));
        Assert.Equal("data", v);
        Assert.Equal(VariableScopeKind.Data, k);
    }

    [Fact]
    public void FindEmptySecrets_reports_only_enabled_empty_secrets_once()
    {
        var rows = new KeyValueEntry[]
        {
            new("a", "", true, true), new("a", "", true, true), new("off", "", false, true),
            new("plain", "", true, false), new("full", "x", true, true), new("b", "", true, true),
        };
        Assert.Equal(["a", "b"], VariableOverrides.FindEmptySecrets(rows));
    }
}
