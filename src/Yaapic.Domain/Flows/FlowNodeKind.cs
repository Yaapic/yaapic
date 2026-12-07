namespace Yaapic.Domain.Flows;

/// <summary>The kinds of node a flow can hold (ADR 0031).</summary>
public enum FlowNodeKind
{
    /// <summary>The single entry point.</summary>
    Start,

    /// <summary>A terminal node.</summary>
    End,

    /// <summary>Sends a saved request.</summary>
    Request,

    /// <summary>Runs a script.</summary>
    Script,

    /// <summary>Branches on checks.</summary>
    Condition,

    /// <summary>Iterates over the items of a JSON array.</summary>
    ForEach,

    /// <summary>Waits for a duration.</summary>
    Delay,

    /// <summary>Assigns flow variables.</summary>
    SetVariable,

    /// <summary>Records test results from checks.</summary>
    Assert,

    /// <summary>Runs another flow as a sub-flow (ADR 0037).</summary>
    Flow,
}
