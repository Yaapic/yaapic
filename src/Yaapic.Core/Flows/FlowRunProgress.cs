namespace Yaapic.Core.Flows;

/// <summary>A progress notification of a flow run.</summary>
/// <param name="Step">The step that just ended, or <see langword="null"/> when a node starts.</param>
/// <param name="RunningNodeId">The node that just started, or <see langword="null"/> when a step ends.</param>
/// <param name="StepCount">The number of steps finished so far.</param>
public sealed record FlowRunProgress(FlowStepResult? Step, Guid? RunningNodeId, int StepCount);
