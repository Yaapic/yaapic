using System.Text.RegularExpressions;
using Yaapic.Domain.Mocks;

namespace Yaapic.Core.Mocks;

/// <summary>Evaluates route conditions against a request (ADR 0028).</summary>
public static class MockConditionEvaluator
{
    /// <summary>Gets the values a condition inspects.</summary>
    /// <param name="c">The condition.</param>
    /// <param name="request">The request.</param>
    /// <param name="parameters">The path parameters captured by the route.</param>
    /// <param name="body">The request body.</param>
    /// <returns>The values, possibly none.</returns>
    public static IReadOnlyList<string> Values(
        MockCondition c, MockHttpRequest request, IReadOnlyDictionary<string, string> parameters, MockRequestBody body)
    {
        switch (c.Source)
        {
            case MockConditionSources.Query:
                return request.QueryValues.Where(q => q.Key == c.Name).Select(q => q.Value).ToList();
            case MockConditionSources.Header:
                return request.Headers
                    .Where(h => string.Equals(h.Key, c.Name, StringComparison.OrdinalIgnoreCase))
                    .Select(h => h.Value).ToList();
            case MockConditionSources.Param:
                return parameters.TryGetValue(c.Name, out var p) ? [p] : [];
            case MockConditionSources.Body when c.Name.Length == 0:
                return body.Text is { } text ? [text] : [];
            case MockConditionSources.Body:
                return MockBodyPath.TryParse(c.Name, out var segments)
                    && body.Root is { } root
                    && MockBodyPathResolver.TryResolve(root, segments, out var node)
                    ? [MockBodyPathResolver.ToConditionText(node)]
                    : [];
            default:
                return [];
        }
    }

    /// <summary>Tells whether one condition is met.</summary>
    /// <param name="c">The condition.</param>
    /// <param name="request">The request.</param>
    /// <param name="parameters">The path parameters captured by the route.</param>
    /// <param name="body">The request body.</param>
    /// <returns><see langword="true"/> when met; an unknown source or operator is never met.</returns>
    public static bool IsMet(
        MockCondition c, MockHttpRequest request, IReadOnlyDictionary<string, string> parameters, MockRequestBody body)
    {
        if (!MockConditionSources.All.Contains(c.Source) || !MockConditionOperators.All.Contains(c.Operator))
        {
            return false;
        }

        var values = Values(c, request, parameters, body);
        return c.Operator switch
        {
            MockConditionOperators.Exists => values.Count > 0,
            MockConditionOperators.Missing => values.Count == 0,
            MockConditionOperators.Equal => values.Any(v => string.Equals(v, c.Value, StringComparison.Ordinal)),
            MockConditionOperators.NotEqual => !values.Any(v => string.Equals(v, c.Value, StringComparison.Ordinal)),
            MockConditionOperators.Contains => values.Any(v => v.Contains(c.Value, StringComparison.Ordinal)),
            MockConditionOperators.NotContains => !values.Any(v => v.Contains(c.Value, StringComparison.Ordinal)),
            _ => values.Any(v => RegexMatches(v, c.Value)),
        };
    }

    /// <summary>Tells whether every enabled condition is met.</summary>
    /// <param name="conditions">The conditions.</param>
    /// <param name="request">The request.</param>
    /// <param name="parameters">The path parameters captured by the route.</param>
    /// <param name="body">The request body.</param>
    /// <returns><see langword="true"/> when all are met, or when none is enabled.</returns>
    public static bool AllMet(
        IReadOnlyList<MockCondition> conditions, MockHttpRequest request,
        IReadOnlyDictionary<string, string> parameters, MockRequestBody body) =>
        conditions.All(c => !c.Enabled || IsMet(c, request, parameters, body));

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
