namespace Yaapic.Domain.Flows;

/// <summary>An assignment of a set-variable node.</summary>
/// <param name="Variable">The flow variable to set.</param>
/// <param name="Source">The value source (<see cref="FlowValueSources"/>).</param>
/// <param name="Name">The header name, JSON path, variable name or template.</param>
public sealed record FlowAssignment(string Variable, string Source, string Name);
