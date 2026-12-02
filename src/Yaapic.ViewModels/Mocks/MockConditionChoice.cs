namespace Yaapic.ViewModels.Mocks;

/// <summary>A source or operator a route condition can use.</summary>
/// <param name="Value">The file value, such as <c>header</c> or <c>notEquals</c>.</param>
/// <param name="Label">The localized display label.</param>
public sealed record MockConditionChoice(string Value, string Label);
