namespace Yaapic.Domain.Flows;

/// <summary>How serious a flow issue is.</summary>
public enum FlowIssueSeverity
{
    /// <summary>The flow cannot run.</summary>
    Error,

    /// <summary>The flow can run but looks wrong.</summary>
    Warning,
}

/// <summary>A problem found in a flow.</summary>
/// <param name="Severity">How serious the issue is.</param>
/// <param name="Code">The issue code (<see cref="FlowIssueCodes"/>).</param>
/// <param name="NodeId">The node concerned, if any.</param>
/// <param name="EdgeId">The edge concerned, if any.</param>
public sealed record FlowIssue(FlowIssueSeverity Severity, string Code, Guid? NodeId, Guid? EdgeId);
