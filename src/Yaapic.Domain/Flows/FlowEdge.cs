namespace Yaapic.Domain.Flows;

/// <summary>A connection from an output port to a node.</summary>
/// <param name="Id">The stable identifier.</param>
/// <param name="From">The source node.</param>
/// <param name="Port">An output port of the source node.</param>
/// <param name="To">The target node.</param>
public sealed record FlowEdge(Guid Id, Guid From, string Port, Guid To);
