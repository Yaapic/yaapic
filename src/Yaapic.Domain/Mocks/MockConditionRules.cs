using System.Text.RegularExpressions;

namespace Yaapic.Domain.Mocks;

/// <summary>Regex settings and checks shared by condition validation and evaluation.</summary>
public static class MockConditionRules
{
    /// <summary>The options every condition regex is built with.</summary>
    public const RegexOptions Options = RegexOptions.CultureInvariant;

    /// <summary>The match timeout applied to each value.</summary>
    public static TimeSpan RegexTimeout { get; } = TimeSpan.FromMilliseconds(100);

    /// <summary>Checks that a pattern compiles.</summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="error">The parser message when the pattern is invalid.</param>
    /// <returns><see langword="true"/> when the pattern compiles.</returns>
    public static bool TryValidateRegex(string pattern, out string? error)
    {
        try
        {
            _ = new Regex(pattern, Options, RegexTimeout);
            error = null;
            return true;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
