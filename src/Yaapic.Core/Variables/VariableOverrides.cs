using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Variables;

/// <summary>Variable overrides taken from process environment variables (ADR 0022).</summary>
public static class VariableOverrides
{
    /// <summary>The environment variable prefix; the rest of the name is the variable it overrides.</summary>
    public const string Prefix = "YAAPIC_VAR_";

    /// <summary>Builds secret override entries from environment variables.</summary>
    /// <param name="variables">The process environment variables.</param>
    /// <returns>The entries for names starting with <see cref="Prefix"/> (ordinal) and a non-empty rest, sorted by name.</returns>
    public static IReadOnlyList<KeyValueEntry> FromEnvironment(IEnumerable<KeyValuePair<string, string?>> variables)
    {
        var byName = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in variables)
        {
            if (key.StartsWith(Prefix, StringComparison.Ordinal) && key.Length > Prefix.Length)
            {
                byName[key[Prefix.Length..]] = value ?? "";
            }
        }

        return [.. byName.Select(p => new KeyValueEntry(p.Key, p.Value, Enabled: true, IsSecret: true))];
    }

    /// <summary>Applies overrides to an environment.</summary>
    /// <param name="environment">The environment, or <see langword="null"/> for none.</param>
    /// <param name="overrides">The overrides.</param>
    /// <returns>
    /// <paramref name="environment"/> itself when there are no overrides; otherwise a copy where matching rows take the override
    /// (enabled, secret) and unmatched overrides are appended.
    /// </returns>
    public static EnvironmentDefinition? Apply(EnvironmentDefinition? environment, IReadOnlyList<KeyValueEntry> overrides)
    {
        if (overrides.Count == 0)
        {
            return environment;
        }

        if (environment is null)
        {
            return new EnvironmentDefinition(Guid.Empty, "", overrides);
        }

        var rows = environment.Variables.ToList();
        foreach (var o in overrides)
        {
            var found = false;
            for (var i = 0; i < rows.Count; i++)
            {
                if (string.Equals(rows[i].Key, o.Key, StringComparison.Ordinal))
                {
                    rows[i] = rows[i] with { Value = o.Value, Enabled = true, IsSecret = true };
                    found = true;
                }
            }

            if (!found)
            {
                rows.Add(o);
            }
        }

        return environment with { Variables = rows };
    }

    /// <summary>Finds secret variables that have no value.</summary>
    /// <param name="rows">The variable rows.</param>
    /// <returns>The distinct names of enabled secret rows with an empty value, in row order.</returns>
    public static IReadOnlyList<string> FindEmptySecrets(IEnumerable<KeyValueEntry> rows) =>
        [.. rows.Where(r => r is { Enabled: true, IsSecret: true, Value.Length: 0 }).Select(r => r.Key).Distinct(StringComparer.Ordinal)];
}
