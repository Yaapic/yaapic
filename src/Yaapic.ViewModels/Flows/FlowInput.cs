using Yaapic.Core.Flows.Canvas;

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

    /// <summary>Alt.</summary>
    Alt = 4,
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

    /// <summary>A: select every node with Control.</summary>
    A,

    /// <summary>C: copy the selected nodes with Control.</summary>
    C,

    /// <summary>X: cut the selected nodes with Control.</summary>
    X,

    /// <summary>V: paste the copied nodes with Control.</summary>
    V,

    /// <summary>S: save with Control.</summary>
    S,

    /// <summary>Enter: run with Control.</summary>
    Enter,

    /// <summary>F2: rename the selected node.</summary>
    F2,

    /// <summary>F5: run (stop with Shift).</summary>
    F5,

    /// <summary>0: fit to view with Control.</summary>
    Zero,

    /// <summary>Plus or equals: zoom in with Control.</summary>
    Plus,

    /// <summary>Minus: zoom out with Control.</summary>
    Minus,
}

/// <summary>What a context menu request points at.</summary>
public enum FlowContextTarget
{
    /// <summary>The empty canvas.</summary>
    Background,

    /// <summary>A node.</summary>
    Node,

    /// <summary>An edge.</summary>
    Edge,
}

/// <summary>How a node shows while a connection is being dragged.</summary>
public enum FlowConnectHint
{
    /// <summary>No connection in progress, or the node the connection starts from.</summary>
    None,

    /// <summary>The connection can be dropped on the node: highlighted.</summary>
    Target,

    /// <summary>The connection cannot end on the node: dimmed.</summary>
    Dimmed,
}

/// <summary>The label of a port shown on hover, for ports that draw no label of their own.</summary>
/// <param name="Text">The port label.</param>
/// <param name="Position">The port centre, in screen pixels.</param>
public sealed record FlowPortHint(string Text, FlowPoint Position);

/// <summary>One entry of a canvas context menu, built by the view models and drawn by the views.</summary>
/// <param name="Text">The label; empty for a separator.</param>
/// <param name="Execute">The action, or <see langword="null"/> for a separator or a submenu.</param>
/// <param name="IsEnabled">Whether the entry can be used.</param>
/// <param name="Shortcut">The shortcut hint shown beside the label, or <see langword="null"/>.</param>
/// <param name="Children">The entries of a submenu, or <see langword="null"/>.</param>
public sealed record FlowMenuItem(string Text, Action? Execute = null, bool IsEnabled = true, string? Shortcut = null, IReadOnlyList<FlowMenuItem>? Children = null)
{
    /// <summary>Gets a separator line.</summary>
    public static FlowMenuItem Separator { get; } = new("");

    /// <summary>Gets a value indicating whether this entry is a separator.</summary>
    public bool IsSeparator => Text.Length == 0;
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
