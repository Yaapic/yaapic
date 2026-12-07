namespace Yaapic.Core.Flows;

/// <summary>How one step of a flow run ended.</summary>
public enum FlowStepOutcome
{
    /// <summary>The step ran and no test failed.</summary>
    Passed,

    /// <summary>The step ran and at least one test or check failed.</summary>
    Failed,

    /// <summary>The step could not complete because of an error.</summary>
    Error,

    /// <summary>The step was skipped.</summary>
    Skipped,
}
