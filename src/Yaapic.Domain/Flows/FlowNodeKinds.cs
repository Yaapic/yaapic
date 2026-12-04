namespace Yaapic.Domain.Flows;

/// <summary>File names of the node kinds.</summary>
public static class FlowNodeKinds
{
    private static readonly string[] Names = ["start", "end", "request", "script", "condition", "forEach", "delay", "setVariable", "assert", "flow"];

    /// <summary>Gets the file name of a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The file name, such as <c>setVariable</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
    public static string ToFileName(FlowNodeKind kind) =>
        (int)kind >= 0 && (int)kind < Names.Length ? Names[(int)kind] : throw new ArgumentOutOfRangeException(nameof(kind));

    /// <summary>Parses a file name (ordinal comparison).</summary>
    /// <param name="name">The file name.</param>
    /// <param name="kind">The kind when the name is known.</param>
    /// <returns><see langword="true"/> when the name is known.</returns>
    public static bool TryParse(string name, out FlowNodeKind kind)
    {
        var i = Array.IndexOf(Names, name);
        kind = i < 0 ? default : (FlowNodeKind)i;
        return i >= 0;
    }
}
