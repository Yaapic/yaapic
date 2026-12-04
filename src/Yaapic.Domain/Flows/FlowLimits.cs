namespace Yaapic.Domain.Flows;

/// <summary>The bounds of a flow.</summary>
public static class FlowLimits
{
    /// <summary>The most nodes in a flow.</summary>
    public const int MaxNodes = 500;

    /// <summary>The most edges in a flow.</summary>
    public const int MaxEdges = 1000;

    /// <summary>The most node executions in one run.</summary>
    public const int MaxSteps = 10_000;

    /// <summary>The longest delay, in milliseconds.</summary>
    public const int MaxDelayMs = 60_000;

    /// <summary>The highest for-each item bound.</summary>
    public const int MaxForEachItems = 10_000;

    /// <summary>The default for-each item bound.</summary>
    public const int DefaultForEachItems = 1000;

    /// <summary>The deepest chain of sub-flows.</summary>
    public const int MaxSubFlowDepth = 8;

    /// <summary>The canvas grid step, in canvas units.</summary>
    public const int Grid = 20;
}
