using Yaapic.Domain.Scripting;

namespace Yaapic.Domain.Flows;

/// <summary>A node of a flow.</summary>
/// <param name="Id">The stable identifier.</param>
/// <param name="Kind">The node kind.</param>
/// <param name="Name">The display name.</param>
/// <param name="X">The left edge, in canvas units.</param>
/// <param name="Y">The top edge, in canvas units.</param>
public sealed record FlowNode(Guid Id, FlowNodeKind Kind, string Name, double X, double Y)
{
    /// <summary>Gets the saved request of a request node.</summary>
    public Guid? RequestId { get; init; }

    /// <summary>Gets the script of a script node.</summary>
    public ScriptBlock? Script { get; init; }

    /// <summary>Gets how the checks of a condition node combine.</summary>
    public FlowMatch Match { get; init; } = FlowMatch.All;

    /// <summary>Gets the checks of a condition or assert node.</summary>
    public IReadOnlyList<FlowCheck> Checks { get; init; } = [];

    /// <summary>Gets the settings of a for-each node.</summary>
    public FlowForEach? ForEach { get; init; }

    /// <summary>Gets the delay of a delay node, in milliseconds.</summary>
    public int DelayMs { get; init; }

    /// <summary>Gets the assignments of a set-variable node.</summary>
    public IReadOnlyList<FlowAssignment> Assignments { get; init; } = [];

    /// <summary>Gets the called flow of a flow node.</summary>
    public Guid? FlowId { get; init; }

    /// <summary>Gets the input mappings of a flow node (<c>Variable</c> is the called flow's input name).</summary>
    public IReadOnlyList<FlowAssignment> Inputs { get; init; } = [];

    /// <summary>Gets the output mappings of a flow node.</summary>
    public IReadOnlyList<FlowOutputMapping> Outputs { get; init; } = [];

    /// <summary>Creates a node with the defaults of its kind.</summary>
    /// <param name="kind">The node kind.</param>
    /// <param name="name">The display name.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <returns>The new node.</returns>
    public static FlowNode Create(FlowNodeKind kind, string name, double x, double y)
    {
        var node = new FlowNode(Guid.NewGuid(), kind, name, x, y);
        return kind switch
        {
            FlowNodeKind.Script => node with { Script = ScriptBlock.Empty },
            FlowNodeKind.ForEach => node with { ForEach = new FlowForEach(FlowValueSources.Body, "") },
            FlowNodeKind.Delay => node with { DelayMs = 1000 },
            _ => node,
        };
    }

    /// <summary>Compares two nodes by value, lists item by item.</summary>
    /// <param name="other">The node to compare with.</param>
    /// <returns><see langword="true"/> when every member is equal.</returns>
    public bool IsEquivalentTo(FlowNode other) =>
        Id == other.Id && Kind == other.Kind && Name == other.Name && X == other.X && Y == other.Y
        && RequestId == other.RequestId && Equals(Script, other.Script) && Match == other.Match
        && Checks.SequenceEqual(other.Checks) && Equals(ForEach, other.ForEach) && DelayMs == other.DelayMs
        && Assignments.SequenceEqual(other.Assignments) && FlowId == other.FlowId
        && Inputs.SequenceEqual(other.Inputs) && Outputs.SequenceEqual(other.Outputs);
}
