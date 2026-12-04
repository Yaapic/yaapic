namespace Yaapic.Domain.Flows;

/// <summary>The codes of <see cref="FlowIssue"/>.</summary>
public static class FlowIssueCodes
{
    /// <summary>The flow has no start node.</summary>
    public const string NoStart = "noStart";

    /// <summary>The flow has several start nodes.</summary>
    public const string SeveralStarts = "severalStarts";

    /// <summary>The flow has more than <see cref="FlowLimits.MaxNodes"/> nodes.</summary>
    public const string TooManyNodes = "tooManyNodes";

    /// <summary>The flow has more than <see cref="FlowLimits.MaxEdges"/> edges.</summary>
    public const string TooManyEdges = "tooManyEdges";

    /// <summary>An edge joins a node that does not exist.</summary>
    public const string EdgeUnknownNode = "edgeUnknownNode";

    /// <summary>An edge leaves a port the source node does not have.</summary>
    public const string EdgeUnknownPort = "edgeUnknownPort";

    /// <summary>An edge ends on the start node.</summary>
    public const string EdgeIntoStart = "edgeIntoStart";

    /// <summary>Two edges are identical.</summary>
    public const string DuplicateEdge = "duplicateEdge";

    /// <summary>A request node has no request.</summary>
    public const string RequestMissingId = "requestMissingId";

    /// <summary>A script node has no script.</summary>
    public const string ScriptEmpty = "scriptEmpty";

    /// <summary>The item bound of a for-each node is out of range.</summary>
    public const string ForEachRange = "forEachRange";

    /// <summary>The item variable of a for-each node is blank.</summary>
    public const string ForEachItemVariable = "forEachItemVariable";

    /// <summary>The source of a for-each node is unknown.</summary>
    public const string ForEachSource = "forEachSource";

    /// <summary>The duration of a delay node is out of range.</summary>
    public const string DelayRange = "delayRange";

    /// <summary>The source of an enabled check is unknown.</summary>
    public const string CheckSource = "checkSource";

    /// <summary>The operator of an enabled check is unknown.</summary>
    public const string CheckOperator = "checkOperator";

    /// <summary>The variable of an assignment is empty.</summary>
    public const string AssignmentVariable = "assignmentVariable";

    /// <summary>The source of an assignment is unknown.</summary>
    public const string AssignmentSource = "assignmentSource";

    /// <summary>A node cannot be reached from the start node.</summary>
    public const string Unreachable = "unreachable";

    /// <summary>A request or script node has nothing on its error port.</summary>
    public const string ErrorPortOpen = "errorPortOpen";

    /// <summary>An assert node has nothing on its fail port.</summary>
    public const string FailPortOpen = "failPortOpen";

    /// <summary>A request node points to a request missing from the tree (added by callers).</summary>
    public const string RequestNotFound = "requestNotFound";
}
