namespace Yaapic.Core.Flows.Canvas;

/// <summary>A point in canvas or screen units.</summary>
/// <param name="X">The horizontal coordinate.</param>
/// <param name="Y">The vertical coordinate.</param>
public readonly record struct FlowPoint(double X, double Y);
