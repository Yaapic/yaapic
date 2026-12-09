using Yaapic.Core.Flows;
using Yaapic.Localization;
using Yaapic.ViewModels.Editing;

namespace Yaapic.ViewModels.Flows;

/// <summary>A final flow variable of the last run, as a row of the results panel's Variables view.</summary>
/// <param name="Name">The variable name.</param>
/// <param name="Value">The value as shown: masked for a secret row, vault values already masked by the runner.</param>
/// <param name="Origin">"Set by node" or "Initial value".</param>
public sealed record FlowVariableRow(string Name, string Value, string Origin)
{
    /// <summary>Builds the row of a kept variable.</summary>
    /// <param name="variable">The variable.</param>
    /// <returns>The row.</returns>
    public static FlowVariableRow From(FlowVariableValue variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return new(
            variable.Name,
            variable.IsSecret && variable.Value.Length > 0 ? KeyValueRowViewModel.Mask : variable.Value,
            variable.SetBy is { } by ? Strings.FlowsVariableSetBy(by) : Strings.FlowsVariableInitial);
    }

    /// <summary>Gets "name = value", which list items expose as their accessible name.</summary>
    /// <returns>The row text.</returns>
    public override string ToString() => $"{Name} = {Value}";
}
