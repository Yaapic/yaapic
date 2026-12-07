namespace Yaapic.Core.Flows.Canvas;

/// <summary>What a canvas point hits.</summary>
public enum FlowHitKind
{
    /// <summary>The background.</summary>
    None,

    /// <summary>The body of a node.</summary>
    Node,

    /// <summary>An output port of a node.</summary>
    OutputPort,

    /// <summary>The input port of a node.</summary>
    InputPort,

    /// <summary>An edge.</summary>
    Edge,
}

/// <summary>The result of a hit test.</summary>
/// <param name="Kind">What was hit.</param>
/// <param name="NodeId">The node, for a node or port hit.</param>
/// <param name="Port">The port name, for a port hit.</param>
/// <param name="EdgeId">The edge, for an edge hit.</param>
public sealed record FlowHit(FlowHitKind Kind, Guid? NodeId, string? Port, Guid? EdgeId)
{
    /// <summary>Gets the hit on the background.</summary>
    public static FlowHit None { get; } = new(FlowHitKind.None, null, null, null);
}
