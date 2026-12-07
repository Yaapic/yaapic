namespace Yaapic.ViewModels.Flows;

/// <summary>The pointer button of a canvas press.</summary>
public enum FlowPointerButton
{
    /// <summary>The left (primary) button.</summary>
    Left,

    /// <summary>The middle button (pans).</summary>
    Middle,

    /// <summary>The right button (ignored in this milestone).</summary>
    Right,
}

/// <summary>The modifier keys held during a canvas pointer or key event.</summary>
[Flags]
public enum FlowModifiers
{
    /// <summary>No modifier.</summary>
    None = 0,

    /// <summary>Shift.</summary>
    Shift = 1,

    /// <summary>Control.</summary>
    Control = 2,
}

/// <summary>The keys the canvas handles.</summary>
public enum FlowKey
{
    /// <summary>Delete: removes the selection.</summary>
    Delete,

    /// <summary>Left arrow.</summary>
    Left,

    /// <summary>Right arrow.</summary>
    Right,

    /// <summary>Up arrow.</summary>
    Up,

    /// <summary>Down arrow.</summary>
    Down,

    /// <summary>Tab: next node (previous with Shift).</summary>
    Tab,

    /// <summary>Z: undo with Control.</summary>
    Z,

    /// <summary>Y: redo with Control.</summary>
    Y,
}

/// <summary>The outcome badge of a node in the current run.</summary>
public enum FlowNodeRunState
{
    /// <summary>Not run yet.</summary>
    None,

    /// <summary>Running now.</summary>
    Running,

    /// <summary>The last step passed.</summary>
    Passed,

    /// <summary>The last step failed.</summary>
    Failed,

    /// <summary>The last step ended with an error.</summary>
    Error,

    /// <summary>The last step was skipped.</summary>
    Skipped,

    /// <summary>The run ended before reaching the node.</summary>
    NotReached,
}

/// <summary>The run state of an edge.</summary>
public enum FlowEdgeRunState
{
    /// <summary>No run, or not shown.</summary>
    None,

    /// <summary>Being travelled now.</summary>
    Active,

    /// <summary>Taken by the run.</summary>
    Taken,

    /// <summary>Taken after a failed or errored step.</summary>
    Failed,

    /// <summary>The run ended without taking it.</summary>
    NotTaken,
}

/// <summary>The phase of the current run on the canvas.</summary>
public enum FlowRunPhase
{
    /// <summary>No run shown.</summary>
    Idle,

    /// <summary>A run is in progress.</summary>
    Running,

    /// <summary>The run ended and its result is shown.</summary>
    Finished,
}

/// <summary>Motion constants shared by both views so the run visuals match.</summary>
public static class FlowRunMotion
{
    /// <summary>Pulse period of the running node glow, in milliseconds.</summary>
    public const int PulsePeriodMs = 1200;

    /// <summary>Dash march period of the active edge, in milliseconds.</summary>
    public const int DashPeriodMs = 800;

    /// <summary>Duration of a colour change, in milliseconds.</summary>
    public const int StateFadeMs = 150;

    /// <summary>Opacity of a node the run never reached.</summary>
    public const double NotReachedOpacity = 0.45;

    /// <summary>Gets the dash pattern (dash, gap) of the active edge, in stroke widths.</summary>
    public static IReadOnlyList<double> ActiveDash { get; } = [6, 4];
}
