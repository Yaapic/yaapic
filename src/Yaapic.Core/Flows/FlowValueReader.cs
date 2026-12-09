using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Yaapic.Core.Mocks;
using Yaapic.Core.Variables;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Mocks;

namespace Yaapic.Core.Flows;

/// <summary>Reads value sources and evaluates checks for the logic nodes of a flow (ADR 0031, ADR 0032).</summary>
/// <remarks>Values are never logged here, they may hold tokens.</remarks>
public static class FlowValueReader
{
    /// <summary>Reads the values of a source.</summary>
    /// <param name="source">The source (<see cref="FlowValueSources"/>).</param>
    /// <param name="name">The header name, JSON path, variable name or template.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="variables">The variables.</param>
    /// <returns>The values, possibly none.</returns>
    public static IReadOnlyList<string> Read(string source, string name, FlowPayload payload, IVariableSource variables)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(variables);
        switch (source)
        {
            case FlowValueSources.Status:
                return payload.StatusCode is { } code ? [code.ToString(CultureInfo.InvariantCulture)] : [];
            case FlowValueSources.Header:
                return payload.Headers
                    .Where(h => string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase))
                    .Select(h => h.Value).ToList();
            case FlowValueSources.Body when name.Length == 0:
                return payload.Body is { } body ? [body] : [];
            case FlowValueSources.Body:
                return TryResolveBody(name, payload, out var node) ? [MockBodyPathResolver.ToConditionText(node)] : [];
            case FlowValueSources.Variable:
                return variables.TryGet(FlowVariableNames.Normalize(name), out var value) ? [value] : [];
            case FlowValueSources.Text:
                return [VariableResolver.Resolve(name, variables).Text];
            default:
                return [];
        }
    }

    /// <summary>Tells whether a check is met.</summary>
    /// <param name="check">The check.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="variables">The variables.</param>
    /// <param name="actual">The first value read, or "(none)"; for assertion messages.</param>
    /// <returns><see langword="true"/> when met; an unknown source or operator is never met.</returns>
    public static bool IsMet(FlowCheck check, FlowPayload payload, IVariableSource variables, out string actual)
    {
        ArgumentNullException.ThrowIfNull(check);
        var values = Read(check.Source, check.Name, payload, variables);
        actual = values.Count > 0 ? values[0] : "(none)";
        if (!FlowOperators.All.Contains(check.Operator))
        {
            return false;
        }

        var expected = VariableResolver.Resolve(check.Value, variables).Text;
        return check.Operator switch
        {
            FlowOperators.Exists => values.Count > 0,
            FlowOperators.Missing => values.Count == 0,
            FlowOperators.Equal => values.Any(v => string.Equals(v, expected, StringComparison.Ordinal)),
            FlowOperators.NotEqual => !values.Any(v => string.Equals(v, expected, StringComparison.Ordinal)),
            FlowOperators.Contains => values.Any(v => v.Contains(expected, StringComparison.Ordinal)),
            FlowOperators.NotContains => !values.Any(v => v.Contains(expected, StringComparison.Ordinal)),
            FlowOperators.GreaterThan => values.Any(v => Compare(v, expected, static (a, b) => a > b)),
            FlowOperators.LessThan => values.Any(v => Compare(v, expected, static (a, b) => a < b)),
            _ => values.Any(v => RegexMatches(v, expected)),
        };
    }

    /// <summary>Tells whether a condition node's checks hold together.</summary>
    /// <param name="match">How the checks combine.</param>
    /// <param name="checks">The checks.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="variables">The variables.</param>
    /// <returns><see langword="true"/> when the enabled checks hold, or when none is enabled.</returns>
    public static bool Matches(FlowMatch match, IReadOnlyList<FlowCheck> checks, FlowPayload payload, IVariableSource variables)
    {
        ArgumentNullException.ThrowIfNull(checks);
        var enabled = checks.Where(c => c.Enabled).ToList();
        if (enabled.Count == 0)
        {
            return true;
        }

        return match == FlowMatch.Any
            ? enabled.Any(c => IsMet(c, payload, variables, out _))
            : enabled.All(c => IsMet(c, payload, variables, out _));
    }

    /// <summary>Gets the display name of a check.</summary>
    /// <param name="check">The check.</param>
    /// <returns>The custom label, or the generated "source name operator value" text.</returns>
    public static string CheckLabel(FlowCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (!string.IsNullOrWhiteSpace(check.Label))
        {
            return check.Label;
        }

        return string.Join(' ', new[] { check.Source, check.Name, check.Operator, check.Value }.Where(p => p.Length > 0));
    }

    /// <summary>Lists the items a for-each node iterates.</summary>
    /// <param name="forEach">The for-each settings.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="variables">The variables.</param>
    /// <param name="items">The first <see cref="FlowForEach.MaxItems"/> items.</param>
    /// <returns><see langword="true"/> when the source gives a JSON array.</returns>
    public static bool TryListItems(FlowForEach forEach, FlowPayload payload, IVariableSource variables, out IReadOnlyList<JsonElement> items)
    {
        ArgumentNullException.ThrowIfNull(forEach);
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(variables);
        items = [];
        JsonElement array = default;
        var found = forEach.Source switch
        {
            FlowValueSources.Body when forEach.Name.Length == 0 => payload.Json is { } whole && (array = whole).ValueKind == JsonValueKind.Array,
            FlowValueSources.Body => TryResolveBody(forEach.Name, payload, out array),
            FlowValueSources.Variable or FlowValueSources.Text => Read(forEach.Source, forEach.Name, payload, variables) is [var text]
                && TryParse(text, out array),
            _ => false,
        };
        if (!found || array.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        items = array.EnumerateArray().Take(Math.Max(forEach.MaxItems, 0)).ToList();
        return true;
    }

    private static bool TryParse(string text, out JsonElement element)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            element = doc.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            element = default;
            return false;
        }
    }

    private static bool TryResolveBody(string path, FlowPayload payload, out JsonElement node)
    {
        node = default;
        return MockBodyPath.TryParse(path, out var segments)
            && payload.Json is { } root
            && MockBodyPathResolver.TryResolve(root, segments, out node);
    }

    private static bool Compare(string left, string right, Func<double, double, bool> compare) =>
        double.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
        && double.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out var b)
        && compare(a, b);

    private static bool RegexMatches(string value, string pattern)
    {
        try
        {
            return Regex.IsMatch(value, pattern, MockConditionRules.Options, MockConditionRules.RegexTimeout);
        }
        catch (Exception ex) when (ex is RegexMatchTimeoutException or ArgumentException)
        {
            return false;
        }
    }
}
