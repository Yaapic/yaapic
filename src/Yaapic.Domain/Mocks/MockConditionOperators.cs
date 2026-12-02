namespace Yaapic.Domain.Mocks;

/// <summary>The comparisons a <see cref="MockCondition"/> can apply (file values).</summary>
public static class MockConditionOperators
{
    /// <summary>Some value equals the condition value.</summary>
    public const string Equal = "equals";

    /// <summary>No value equals the condition value.</summary>
    public const string NotEqual = "notEquals";

    /// <summary>Some value contains the condition value.</summary>
    public const string Contains = "contains";

    /// <summary>No value contains the condition value.</summary>
    public const string NotContains = "notContains";

    /// <summary>Some value matches the condition value as a regular expression.</summary>
    public const string Matches = "regex";

    /// <summary>At least one value exists.</summary>
    public const string Exists = "exists";

    /// <summary>No value exists.</summary>
    public const string Missing = "missing";

    /// <summary>Every accepted operator.</summary>
    public static IReadOnlyList<string> All { get; } = [Equal, NotEqual, Contains, NotContains, Matches, Exists, Missing];

    /// <summary>Tells whether an operator reads the condition value.</summary>
    /// <param name="op">The operator.</param>
    /// <returns><see langword="false"/> for <c>exists</c> and <c>missing</c>.</returns>
    public static bool UsesValue(string op) => op is not (Exists or Missing);
}
