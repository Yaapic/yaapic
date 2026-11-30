using Yaapic.Core.Runner;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Runner;

public class RunPlanBuilderFindFolderTests
{
    private static readonly CollectionNode[] Tree =
    [
        CollectionNode.ForFolder(FolderDefinition.Create("A"),
        [
            CollectionNode.ForFolder(FolderDefinition.Create("B"), []),
            CollectionNode.ForRequest(HttpRequestDefinition.Create("req")),
        ]),
    ];

    [Theory]
    [InlineData("A", "A")]
    [InlineData("A/B", "B")]
    [InlineData("/A/B", "B")]
    [InlineData("A/B/", "B")]
    public void Finds_folders(string path, string name) =>
        Assert.Equal(name, RunPlanBuilder.FindFolder(Tree, path)?.Name);

    [Theory]
    [InlineData("a")]
    [InlineData("A/req")]
    [InlineData("A/Z")]
    [InlineData("Z/B")]
    public void Returns_null_when_not_a_folder(string path) =>
        Assert.Null(RunPlanBuilder.FindFolder(Tree, path));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("A//B")]
    public void Throws_for_invalid_paths(string path) =>
        Assert.Throws<ArgumentException>(() => RunPlanBuilder.FindFolder(Tree, path));
}
