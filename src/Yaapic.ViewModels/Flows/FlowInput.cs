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
}
