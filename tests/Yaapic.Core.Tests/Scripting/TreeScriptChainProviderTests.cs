using Yaapic.Core.Scripting;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Tests.Scripting;

public class TreeScriptChainProviderTests
{
    private static FolderDefinition Folder(string name, string script) =>
        FolderDefinition.Create(name) with { Scripts = new ScriptSet(new ScriptBlock(ScriptLanguage.JavaScript, script), ScriptBlock.Empty) };

    [Fact]
    public void Request_at_the_root_of_a_collection_has_one_step()
    {
        var request = HttpRequestDefinition.Create("r");
        var tree = new[] { CollectionNode.ForFolder(Folder("C", "c"), [CollectionNode.ForRequest(request)]) };

        var steps = new TreeScriptChainProvider(tree).GetAncestors(request.Id).Steps;

        Assert.Equal(["C"], steps.Select(s => s.Origin));
    }

    [Fact]
    public void Nested_request_gets_steps_outermost_first_with_scripts()
    {
        var request = HttpRequestDefinition.Create("r");
        var inner = Folder("B", "b");
        var mid = Folder("A", "a");
        var tree = new[]
        {
            CollectionNode.ForFolder(Folder("C", "c"),
                [CollectionNode.ForFolder(mid, [CollectionNode.ForFolder(inner, [CollectionNode.ForRequest(request)])])]),
        };

        var steps = new TreeScriptChainProvider(tree).GetAncestors(request.Id).Steps;

        Assert.Equal(["C", "A", "B"], steps.Select(s => s.Origin));
        Assert.Equal(inner.Scripts, steps[2].Scripts);
        Assert.Equal(mid.Scripts, steps[1].Scripts);
    }

    [Fact]
    public void Unknown_request_has_an_empty_chain()
    {
        var tree = new[] { CollectionNode.ForFolder(Folder("C", "c"), []) };

        Assert.Empty(new TreeScriptChainProvider(tree).GetAncestors(Guid.NewGuid()).Steps);
    }
}
