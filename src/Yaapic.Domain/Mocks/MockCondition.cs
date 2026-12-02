namespace Yaapic.Domain.Mocks;

/// <summary>One condition a request must meet for a mock route to match (ADR 0028).</summary>
/// <param name="Source">The inspected part of the request, one of <see cref="MockConditionSources.All"/>.</param>
/// <param name="Name">The parameter, header or JSON path name; may be empty for <c>body</c>.</param>
/// <param name="Operator">The comparison, one of <see cref="MockConditionOperators.All"/>.</param>
/// <param name="Value">The compared value, ignored by <c>exists</c> and <c>missing</c>.</param>
/// <param name="Enabled">Whether the condition is evaluated and validated.</param>
public sealed record MockCondition(string Source, string Name, string Operator, string Value, bool Enabled = true);
