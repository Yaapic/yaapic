using Yaapic.Domain.Http;

namespace Yaapic.Domain.Flows;

/// <summary>A flow: initial variables, nodes and edges.</summary>
/// <param name="Id">The stable identifier.</param>
/// <param name="Name">The display name.</param>
/// <param name="Variables">The initial flow variables.</param>
/// <param name="Nodes">The nodes.</param>
/// <param name="Edges">The edges.</param>
public sealed record FlowDefinition(Guid Id, string Name, IReadOnlyList<KeyValueEntry> Variables, IReadOnlyList<FlowNode> Nodes, IReadOnlyList<FlowEdge> Edges)
{
    /// <summary>Gets the declared inputs of the flow.</summary>
    public IReadOnlyList<FlowInput> Inputs { get; init; } = [];

    /// <summary>Gets the declared outputs of the flow.</summary>
    public IReadOnlyList<FlowOutput> Outputs { get; init; } = [];

    /// <summary>Creates a flow holding only a start node.</summary>
    /// <param name="name">The display name.</param>
    /// <returns>The new flow.</returns>
    public static FlowDefinition Create(string name) =>
        new(Guid.NewGuid(), name, [], [FlowNode.Create(FlowNodeKind.Start, "Start", 40, 120)], []);

    /// <summary>Finds a node by id.</summary>
    /// <param name="id">The node id.</param>
    /// <returns>The node, or <see langword="null"/>.</returns>
    public FlowNode? FindNode(Guid id) => Nodes.FirstOrDefault(n => n.Id == id);

    /// <summary>Compares two flows by value, lists item by item.</summary>
    /// <param name="other">The flow to compare with.</param>
    /// <returns><see langword="true"/> when every member is equal.</returns>
    public bool IsEquivalentTo(FlowDefinition other) =>
        Id == other.Id && Name == other.Name && Variables.SequenceEqual(other.Variables) && Edges.SequenceEqual(other.Edges)
        && Inputs.SequenceEqual(other.Inputs) && Outputs.SequenceEqual(other.Outputs)
        && Nodes.Count == other.Nodes.Count && Nodes.Zip(other.Nodes).All(p => p.First.IsEquivalentTo(p.Second));
}
