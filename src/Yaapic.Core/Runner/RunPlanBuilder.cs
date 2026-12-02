using Yaapic.Domain.Collections;

namespace Yaapic.Core.Runner;

/// <summary>Builds the request list of a run.</summary>
public static class RunPlanBuilder
{
    /// <summary>Lists the requests of a folder, depth first, in <see cref="CollectionNode.Children"/> order.</summary>
    /// <param name="folder">The run folder.</param>
    /// <returns>The requests with their folder paths.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="folder"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="folder"/> is a request node.</exception>
    public static IReadOnlyList<RunItem> ListRequests(CollectionNode folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (folder.Kind != CollectionNodeKind.Folder)
        {
            throw new ArgumentException("The run root must be a folder.", nameof(folder));
        }

        List<RunItem> items = [];
        Walk(folder, folder.Name, items);
        return items;
    }

    /// <summary>Finds a folder by its <c>/</c>-separated path, the first segment naming a collection.</summary>
    /// <param name="roots">The root nodes of the collection tree.</param>
    /// <param name="path">The path; one leading or trailing <c>/</c> is ignored. Names match ordinally, case-sensitively.</param>
    /// <returns>The folder, or <see langword="null"/> when a segment is missing or names a request.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="roots"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is null, empty, whitespace or has an empty segment.</exception>
    public static CollectionNode? FindFolder(IReadOnlyList<CollectionNode> roots, string path)
    {
        ArgumentNullException.ThrowIfNull(roots);
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("The folder path must not be empty.", nameof(path));
        }

        string trimmed = path;
        if (trimmed.StartsWith('/')) trimmed = trimmed[1..];
        if (trimmed.EndsWith('/')) trimmed = trimmed[..^1];
        string[] segments = trimmed.Split('/');
        if (segments.Any(static s => s.Length == 0))
        {
            throw new ArgumentException("The folder path must not have an empty segment.", nameof(path));
        }

        IReadOnlyList<CollectionNode> level = roots;
        CollectionNode? found = null;
        foreach (string segment in segments)
        {
            found = level.FirstOrDefault(n => n.Kind == CollectionNodeKind.Folder && string.Equals(n.Name, segment, StringComparison.Ordinal));
            if (found is null) return null;
            level = found.Children;
        }

        return found;
    }

    private static void Walk(CollectionNode folder, string path, List<RunItem> items)
    {
        foreach (CollectionNode child in folder.Children)
        {
            if (child.Kind == CollectionNodeKind.Folder)
            {
                Walk(child, $"{path}/{child.Name}", items);
            }
            else
            {
                items.Add(new RunItem(child.Request!, path));
            }
        }
    }
}
