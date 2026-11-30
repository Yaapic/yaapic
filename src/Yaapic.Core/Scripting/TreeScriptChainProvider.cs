using Yaapic.Domain.Collections;

namespace Yaapic.Core.Scripting;

/// <summary>An <see cref="IScriptChainProvider"/> reading the folders of a loaded collection tree, without any view model.</summary>
/// <param name="roots">The root nodes of the collection tree.</param>
public sealed class TreeScriptChainProvider(IReadOnlyList<CollectionNode> roots) : IScriptChainProvider
{
    /// <inheritdoc/>
    public ScriptChain GetAncestors(Guid requestId)
    {
        foreach (CollectionNode root in roots)
        {
            if (FindPath(root, requestId) is { } path)
            {
                return new([.. path.Select(static f => new ScriptStep(f.Folder!.Name, f.Folder.Scripts))]);
            }
        }

        return new([]);
    }

    private static List<CollectionNode>? FindPath(CollectionNode node, Guid requestId)
    {
        if (node.Kind != CollectionNodeKind.Folder)
        {
            return null;
        }

        if (node.Children.Any(c => c.Kind == CollectionNodeKind.Request && c.Id == requestId))
        {
            return [node];
        }

        foreach (CollectionNode child in node.Children)
        {
            if (FindPath(child, requestId) is { } path)
            {
                path.Insert(0, node);
                return path;
            }
        }

        return null;
    }
}
