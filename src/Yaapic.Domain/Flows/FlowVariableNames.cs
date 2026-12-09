namespace Yaapic.Domain.Flows;

/// <summary>Reads the flow variable names users type in the node fields.</summary>
public static class FlowVariableNames
{
    /// <summary>Gets the name a flow variable is stored and looked up under: trimmed, without the braces of a <c>{{name}}</c> reference.</summary>
    /// <param name="name">The name as typed, for example <c>token</c>, <c> token </c> or <c>{{token}}</c>.</param>
    /// <returns>The name, for example <c>token</c>; empty for null.</returns>
    /// <remarks>Names stay case-sensitive, like the <c>{{name}}</c> lookup of requests.</remarks>
    public static string Normalize(string? name)
    {
        var text = (name ?? "").Trim();
        return text.Length > 4 && text.StartsWith("{{", StringComparison.Ordinal) && text.EndsWith("}}", StringComparison.Ordinal)
            ? text[2..^2].Trim()
            : text;
    }
}
