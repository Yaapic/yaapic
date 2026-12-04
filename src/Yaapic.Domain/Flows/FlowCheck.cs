namespace Yaapic.Domain.Flows;

/// <summary>A check of a condition or assert node.</summary>
/// <param name="Source">The value source (<see cref="FlowValueSources"/>).</param>
/// <param name="Name">The header name, JSON path, variable name or template.</param>
/// <param name="Operator">The comparison (<see cref="FlowOperators"/>).</param>
/// <param name="Value">The expected value, a template.</param>
/// <param name="Enabled">Whether the check is evaluated.</param>
/// <param name="Label">The test name of an assert check; empty to generate one.</param>
public sealed record FlowCheck(string Source, string Name, string Operator, string Value, bool Enabled = true, string Label = "");
