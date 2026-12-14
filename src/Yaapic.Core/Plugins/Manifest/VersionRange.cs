using Yaapic.Core.Updates;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Manifest;

/// <summary>A set of version comparators that must all hold, such as <c>&gt;=0.6.0 &lt;1.0.0</c>.</summary>
public sealed record VersionRange
{
    private static readonly string[] Operators = [">=", "<=", ">", "<", "="];

    private VersionRange(IReadOnlyList<(string Operator, AppVersion Version)> comparators) => Comparators = comparators;

    private IReadOnlyList<(string Operator, AppVersion Version)> Comparators { get; }

    /// <summary>Parses a range of space-separated comparators (<c>&gt;=</c>, <c>&gt;</c>, <c>&lt;=</c>, <c>&lt;</c>, <c>=</c>).</summary>
    /// <param name="text">The range text.</param>
    /// <param name="range">The parsed range, or <see langword="null"/> on failure.</param>
    /// <param name="error">The localised error, or <see langword="null"/> on success.</param>
    /// <returns><see langword="true"/> when the range is valid.</returns>
    public static bool TryParse(string? text, out VersionRange? range, out string? error)
    {
        range = null;
        var tokens = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            error = Strings.PluginRangeEmpty;
            return false;
        }

        var comparators = new List<(string, AppVersion)>();
        foreach (var token in tokens)
        {
            var op = Operators.FirstOrDefault(o => token.StartsWith(o, StringComparison.Ordinal));
            if (op is null || !AppVersion.TryParse(token[op.Length..], out var version))
            {
                error = Strings.PluginRangeComparator(token);
                return false;
            }

            comparators.Add((op, version));
        }

        range = new VersionRange(comparators);
        error = null;
        return true;
    }

    /// <summary>Tells whether every comparator holds for a version (SemVer precedence).</summary>
    /// <param name="version">The version to test.</param>
    /// <returns><see langword="true"/> when the version is in the range.</returns>
    public bool Includes(AppVersion version) => Comparators.All(c => c.Operator switch
    {
        ">=" => version >= c.Version,
        ">" => version > c.Version,
        "<=" => version <= c.Version,
        "<" => version < c.Version,
        _ => version.CompareTo(c.Version) == 0,
    });

    /// <summary>Gets the normalised text: comparators separated by one space.</summary>
    /// <returns>The range text.</returns>
    public override string ToString() => string.Join(' ', Comparators.Select(c => c.Operator + c.Version));
}
