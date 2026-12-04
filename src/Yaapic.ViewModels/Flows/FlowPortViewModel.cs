namespace Yaapic.ViewModels.Flows;

/// <summary>A port of a node, positioned relative to the node's top-left corner.</summary>
/// <param name="Name">The port name (<c>in</c>, <c>out</c>, <c>error</c>, ...).</param>
/// <param name="Label">The text drawn next to the port; empty for the input and for a lone <c>out</c>.</param>
/// <param name="X">The horizontal position relative to the node, in canvas units.</param>
/// <param name="Y">The vertical position relative to the node, in canvas units.</param>
/// <param name="IsOutput">Whether the port is an output.</param>
public sealed record FlowPortViewModel(string Name, string Label, double X, double Y, bool IsOutput);
