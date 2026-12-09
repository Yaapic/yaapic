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

    /// <summary>The most response body bytes the app keeps per request step to show after a run.</summary>
    public const int MaxKeptResponseBytes = 256 * 1024;

    /// <summary>The most response body bytes the app keeps over one run; later responses are not kept.</summary>
    public const int MaxKeptResponseBytesPerRun = 16 * 1024 * 1024;

    /// <summary>The most flow runs the app keeps per flow for the session, newest first.</summary>
    public const int MaxRunsPerFlow = 5;

    /// <summary>The most kept response body bytes over every run of the session history; the oldest runs lose their responses first.</summary>
    public const int MaxKeptResponseBytesPerSession = 2 * MaxKeptResponseBytesPerRun;

    /// <summary>The canvas grid step, in canvas units.</summary>
    public const int Grid = 20;
}
