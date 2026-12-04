namespace Yaapic.Domain.Flows;

/// <summary>Where a check, assignment or loop reads its value from.</summary>
public static class FlowValueSources
{
    /// <summary>The status code of the payload response.</summary>
    public const string Status = "status";

    /// <summary>A header of the payload response.</summary>
    public const string Header = "header";

    /// <summary>The payload body, optionally through a JSON path.</summary>
    public const string Body = "body";

    /// <summary>A variable resolved through every layer.</summary>
    public const string Variable = "variable";

    /// <summary>A template whose variables are resolved.</summary>
    public const string Text = "text";

    /// <summary>Every accepted source.</summary>
    public static IReadOnlyList<string> All { get; } = [Status, Header, Body, Variable, Text];
}
