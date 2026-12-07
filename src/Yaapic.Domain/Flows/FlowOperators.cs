using Yaapic.Domain.Mocks;

namespace Yaapic.Domain.Flows;

/// <summary>The comparisons a <see cref="FlowCheck"/> can apply.</summary>
public static class FlowOperators
{
    /// <summary>Equality.</summary>
    public const string Equal = MockConditionOperators.Equal;

    /// <summary>Inequality.</summary>
    public const string NotEqual = MockConditionOperators.NotEqual;

    /// <summary>Substring match.</summary>
    public const string Contains = MockConditionOperators.Contains;

    /// <summary>No substring match.</summary>
    public const string NotContains = MockConditionOperators.NotContains;

    /// <summary>Regular expression match.</summary>
    public const string Matches = MockConditionOperators.Matches;

    /// <summary>The value exists.</summary>
    public const string Exists = MockConditionOperators.Exists;

    /// <summary>The value is missing.</summary>
    public const string Missing = MockConditionOperators.Missing;

    /// <summary>Numeric greater than.</summary>
    public const string GreaterThan = "greaterThan";

    /// <summary>Numeric less than.</summary>
    public const string LessThan = "lessThan";

    /// <summary>Every accepted operator.</summary>
    public static IReadOnlyList<string> All { get; } = [Equal, NotEqual, Contains, NotContains, Matches, Exists, Missing, GreaterThan, LessThan];

    /// <summary>Tells whether an operator reads the check value.</summary>
    /// <param name="op">The operator.</param>
    /// <returns><see langword="false"/> for <c>exists</c> and <c>missing</c>.</returns>
    public static bool NeedsValue(string op) => MockConditionOperators.UsesValue(op);
}
