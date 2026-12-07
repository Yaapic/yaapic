using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Runner;

public class StaticRunScopeSourceTests
{
    private static readonly HttpRequestDefinition Request = HttpRequestDefinition.Create("r");

    private static CollectionNode Collection(string name, string variable, params CollectionNode[] children) =>
        CollectionNode.ForFolder(FolderDefinition.Create(name) with { Variables = [new(variable, "1")] }, children);

    private static CollectionNode[] Tree() =>
        [Collection("A", "a", CollectionNode.ForRequest(Request)), Collection("B", "b")];

    private static EnvironmentDefinition Env() => new(Guid.NewGuid(), "e", [new("e", "1")]);

    [Fact]
    public void Scopes_carry_environment_own_collection_and_globals()
    {
        var env = Env();
        var globals = new KeyValueEntry[] { new("g", "1") };

        var scopes = new StaticRunScopeSource(Tree(), env, globals).GetScopes(Request.Id);

        Assert.Same(env, scopes.Environment);
        Assert.Equal([new KeyValueEntry("a", "1")], scopes.Collection);
        Assert.Equal(globals, scopes.Globals);
    }

    [Fact]
    public void Writable_scopes_depend_on_environment_and_collection()
    {
        Assert.Equal(
            [VariableScopeKind.Environment, VariableScopeKind.Collection, VariableScopeKind.Globals],
            new StaticRunScopeSource(Tree(), Env(), []).GetWritableScopes(Request.Id));
        Assert.Equal(
            [VariableScopeKind.Collection, VariableScopeKind.Globals],
            new StaticRunScopeSource(Tree(), null, []).GetWritableScopes(Request.Id));
        Assert.Equal([VariableScopeKind.Globals], new StaticRunScopeSource(Tree(), null, []).GetWritableScopes(Guid.NewGuid()));
    }

    [Fact]
    public void No_request_gives_environment_and_globals_without_collection()
    {
        var env = Env();
        var source = new StaticRunScopeSource(Tree(), env, [new("g", "1")]);

        var scopes = source.GetScopes(Guid.Empty);

        Assert.Same(env, scopes.Environment);
        Assert.Empty(scopes.Collection);
        Assert.Single(scopes.Globals);
        Assert.Equal([VariableScopeKind.Environment, VariableScopeKind.Globals], source.GetWritableScopes(Guid.Empty));
    }

    [Fact]
    public async Task Persist_returns_empty_and_changes_nothing()
    {
        var source = new StaticRunScopeSource(Tree(), Env(), []);

        var errors = await source.PersistAsync(Request.Id, [new VariableChange(VariableScopeKind.Globals, "x", "1")], CancellationToken.None);

        Assert.Empty(errors);
        Assert.Empty(source.GetScopes(Request.Id).Globals);
    }
}
