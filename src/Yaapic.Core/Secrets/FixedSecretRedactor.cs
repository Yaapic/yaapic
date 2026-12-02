namespace Yaapic.Core.Secrets;

/// <summary>
/// Replaces a fixed set of secret values with a mask (ordinal, case-sensitive), for headless runs that have no vault.
/// Values shorter than four characters are ignored, as in the vault rule.
/// </summary>
public sealed class FixedSecretRedactor : ISecretRedactor
{
    private readonly string[] _values;

    /// <summary>Creates a redactor for a set of secret values.</summary>
    /// <param name="values">The secret values; duplicates and values shorter than four characters are dropped.</param>
    public FixedSecretRedactor(IEnumerable<string> values) =>
        // Longest first so a secret containing a shorter one is replaced whole.
        _values = [.. values.Where(v => v is { Length: >= 4 }).Distinct(StringComparer.Ordinal).OrderByDescending(v => v.Length)];

    /// <inheritdoc/>
    public string Redact(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        foreach (var value in _values)
        {
            text = text.Replace(value, SecretMask.Value, StringComparison.Ordinal);
        }

        return text;
    }
}
