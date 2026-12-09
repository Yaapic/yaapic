using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Core.Responses;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>
/// The flow canvas: nodes and edges ready to draw, the viewport, and every pointer and keyboard interaction of ADR 0031, so the views
/// only draw and forward events in screen pixels.
/// </summary>
public sealed partial class FlowCanvasViewModel : ObservableObject
{
    private const int UndoLevels = 50;
    private const double ClickSlop = 3;
    private const double ButtonZoomFactor = 1.2;
    private const double AddNodeGap = 3 * FlowGeometry.Grid;

    /// <summary>The zoom under which <see cref="Reveal"/> zooms to 1 so the node is readable.</summary>
    public const double RevealZoom = 0.75;

    private readonly List<FlowDefinition> _undo = [];
    private readonly Stack<FlowDefinition> _redo = new();
    private readonly List<Guid> _selectedNodes = [];
    private readonly Dictionary<Guid, FlowPoint> _dragOrigins = [];
    private readonly List<FlowEdgeViewModel> _lastTaken = [];
    private readonly Dictionary<Guid, FlowEdgeRunState> _takenState = [];
    private IFlowRequestResolver _requests;
    private IReadOnlyList<FlowDefinition> _flows = [];
    private FlowDefinition _flow = new(Guid.Empty, "", [], [], []);
    private FlowViewport _viewport = FlowViewport.Default;
    private double _width;
    private double _height;
    private bool _fitPending;
    private bool _fitted;
    private string? _lastCoalesceKey;
    private Guid? _selectedEdge;
    private IReadOnlyList<FlowIssueRow> _issueRows = [];

    private PointerMode _mode;
    private FlowPoint _pressScreen;
    private FlowPoint _lastScreen;
    private bool _pressOnBackground;
    private Guid _connectFrom;
    private string _connectPort = "";
    private IReadOnlyList<FlowNode> _clipNodes = [];
    private IReadOnlyList<FlowEdge> _clipEdges = [];
    private int _pasteCount;
    private Guid? _retarget;
    private List<Guid> _marqueeBase = [];

    [ObservableProperty]
    private FlowBezier? _pendingEdge;

    [ObservableProperty]
    private FlowRect? _marquee;

    [ObservableProperty]
    private FlowPortHint? _portHint;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunAnimated))]
    private FlowRunPhase _runPhase;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunAnimated))]
    private bool _reduceMotion;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddNodeCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    private bool _isReadOnly;

    /// <summary>Initializes a new instance of the <see cref="FlowCanvasViewModel"/> class.</summary>
    /// <param name="requests">Finds the saved requests named by request nodes.</param>
    public FlowCanvasViewModel(IFlowRequestResolver requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        _requests = requests;
    }

    private enum PointerMode
    {
        Idle,
        Panning,
        DraggingNodes,
        Connecting,
        Selecting,
    }

    /// <summary>Raised after <see cref="SetRequests"/>.</summary>
    public event EventHandler? RequestsChanged;

    /// <summary>Raised after <see cref="SetFlows"/>.</summary>
    public event EventHandler? FlowsChanged;

    /// <summary>Gets the resolver of the saved requests named by request nodes.</summary>
    public IFlowRequestResolver Requests => _requests;

    /// <summary>Gets the saved flows of the workspace that flow nodes can call.</summary>
    public IReadOnlyList<FlowDefinition> Flows => _flows;

    /// <summary>Raised after every change of <see cref="Definition"/>, undoable or not.</summary>
    public event EventHandler? DefinitionChanged;

    /// <summary>Raised when the user asks to rename the selected node (F2, the context menu); the view focuses the name box of the inspector.</summary>
    public event EventHandler? RenameRequested;

    /// <summary>Raised with a screen position when a connection is released on empty canvas; the view opens the kind menu there (<see cref="AddConnectedNodeAt"/>).</summary>
    public event EventHandler<FlowPoint>? ConnectionDropped;

    /// <summary>Raised with the node id when the user double clicks a node; the section opens the request or flow it calls.</summary>
    public event EventHandler<Guid>? NodeActivated;

    /// <summary>Raised when a connection is released on a node it cannot connect to.</summary>
    public event EventHandler? ConnectionRejected;

    /// <summary>Raised when the selected nodes or edge change.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Gets the edited flow.</summary>
    public FlowDefinition Definition => _flow;

    /// <summary>Gets the validation issues of the flow as display rows, refreshed with every change of the flow, the requests or the flows.</summary>
    public IReadOnlyList<FlowIssueRow> IssueRows => _issueRows;

    /// <summary>Gets the nodes, in the flow's order (updated in place).</summary>
    public ObservableCollection<FlowNodeViewModel> Nodes { get; } = [];

    /// <summary>Gets the drawable edges (updated in place).</summary>
    public ObservableCollection<FlowEdgeViewModel> Edges { get; } = [];

    /// <summary>Gets the zoom factor.</summary>
    public double Zoom => _viewport.Zoom;

    /// <summary>Gets the horizontal offset, in screen pixels.</summary>
    public double OffsetX => _viewport.OffsetX;

    /// <summary>Gets the vertical offset, in screen pixels.</summary>
    public double OffsetY => _viewport.OffsetY;

    /// <summary>Gets the zoom as a percentage text, "{n} %".</summary>
    public string ZoomText => Math.Round(Zoom * 100).ToString(CultureInfo.CurrentCulture) + " %";

    /// <summary>Gets the single selected node, or <see langword="null"/> when none or several are selected.</summary>
    public FlowNodeViewModel? SelectedNode => _selectedNodes.Count == 1 ? FindNodeVm(_selectedNodes[0]) : null;

    /// <summary>Gets the selected edge, or <see langword="null"/>.</summary>
    public FlowEdgeViewModel? SelectedEdge => _selectedEdge is { } id ? Edges.FirstOrDefault(e => e.Id == id) : null;

    /// <summary>Gets a value indicating whether the run visuals animate: a run in progress and no reduced-motion request.</summary>
    public bool IsRunAnimated => RunPhase == FlowRunPhase.Running && !ReduceMotion;

    /// <summary>Gets the validation issues tied to one node.</summary>
    /// <param name="nodeId">The node id.</param>
    /// <returns>The rows, errors first.</returns>
    public IReadOnlyList<FlowIssueRow> IssuesOf(Guid nodeId) => [.. _issueRows.Where(r => r.NodeId == nodeId)];

    /// <summary>Gets the ids of the selected nodes, in selection order.</summary>
    public IReadOnlyList<Guid> SelectedNodeIds => [.. _selectedNodes];

    /// <summary>Loads a flow: rebuilds nodes and edges, clears the selection and the undo history, fits the viewport when its size is known.</summary>
    /// <param name="flow">The flow to show.</param>
    public void Load(FlowDefinition flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        _mode = PointerMode.Idle;
        PendingEdge = null;
        Marquee = null;
        PortHint = null;
        _retarget = null;
        _undo.Clear();
        _redo.Clear();
        _lastCoalesceKey = null;
        Nodes.Clear();
        Edges.Clear();
        SetSelection([], null);
        SetFlow(flow);
        _lastTaken.Clear();
        _takenState.Clear();
        RunPhase = FlowRunPhase.Idle;
        _fitPending = true;
        _fitted = false;
        Fit();
    }

    /// <summary>Applies an edit made outside the canvas (the inspector) as one undo step.</summary>
    /// <param name="flow">The edited flow.</param>
    /// <param name="coalesceKey">When equal to the previous call's key, the edit joins the previous undo step (typing in one field).</param>
    public void Apply(FlowDefinition flow, string? coalesceKey = null)
    {
        ArgumentNullException.ThrowIfNull(flow);
        Commit(flow, coalesceKey);
    }

    /// <summary>Replaces the request resolver and refreshes the summaries and warnings.</summary>
    /// <param name="requests">The new resolver.</param>
    public void SetRequests(IFlowRequestResolver requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        _requests = requests;
        Sync();
        RequestsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Replaces the saved workspace flows and refreshes the summaries and warnings of flow nodes.</summary>
    /// <param name="flows">The saved flows.</param>
    public void SetFlows(IReadOnlyList<FlowDefinition> flows)
    {
        ArgumentNullException.ThrowIfNull(flows);
        _flows = flows;
        Sync();
        FlowsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sets the size of the visible area; fits the flow when a load waits for it.</summary>
    /// <param name="width">The width, in screen pixels.</param>
    /// <param name="height">The height, in screen pixels.</param>
    public void SetViewportSize(double width, double height)
    {
        var (oldWidth, oldHeight) = (_width, _height);
        var bounds = FlowGeometry.ContentBounds(_flow);
        var wasVisible = bounds is { } b0 && IsVisible(b0);
        _width = width;
        _height = height;
        if (_fitPending)
        {
            Fit();
            return;
        }

        if (oldWidth <= 0 || oldHeight <= 0)
        {
            return;
        }

        if (_fitted && (width != oldWidth || height != oldHeight))
        {
            Fit();
            return;
        }

        SetViewport(_viewport.PanBy((width - oldWidth) / 2, (height - oldHeight) / 2));
        if (wasVisible && bounds is { } b1 && !IsVisible(b1))
        {
            Fit();
        }
    }

    private bool IsVisible(FlowRect r)
    {
        var tl = _viewport.ToScreen(new FlowPoint(r.X, r.Y));
        var br = _viewport.ToScreen(new FlowPoint(r.X + r.Width, r.Y + r.Height));
        return tl.X >= 0 && tl.Y >= 0 && br.X <= _width && br.Y <= _height;
    }

    /// <summary>Handles a pointer press.</summary>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    /// <param name="button">The pressed button.</param>
    /// <param name="modifiers">The held modifier keys.</param>
    public void PointerPressed(double x, double y, FlowPointerButton button, FlowModifiers modifiers)
    {
        var screen = new FlowPoint(x, y);
        _pressScreen = screen;
        _lastScreen = screen;
        PortHint = null;
        if (button == FlowPointerButton.Right)
        {
            return;
        }

        if (button == FlowPointerButton.Middle)
        {
            StartPanning(false);
            return;
        }

        var canvas = _viewport.ToCanvas(screen);
        // The target end of the selected edge is grabbed before the input port under it: dragging it re-targets the edge.
        if (!IsReadOnly && SelectedEdge is { } edge && Distance(canvas, edge.Curve.P3) <= FlowGeometry.PortRadius / Zoom)
        {
            StartConnecting(edge.From, edge.Port, edge.Id);
            return;
        }

        var hit = FlowHitTester.HitTest(_flow, canvas, Zoom);
        switch (hit.Kind)
        {
            case FlowHitKind.OutputPort when !IsReadOnly:
                StartConnecting(hit.NodeId!.Value, hit.Port!, null);
                PendingEdge = FlowGeometry.Edge(FlowGeometry.OutputPort(_flow.FindNode(_connectFrom)!, _connectPort), canvas);
                break;
            case FlowHitKind.Node or FlowHitKind.InputPort or FlowHitKind.OutputPort:
                PressNode(hit.NodeId!.Value, modifiers);
                break;
            case FlowHitKind.Edge:
                SetSelection([], hit.EdgeId);
                break;
            // Shift or Ctrl on the background draws a selection rectangle; a plain drag keeps panning.
            case FlowHitKind.None when (modifiers & (FlowModifiers.Control | FlowModifiers.Shift)) != 0:
                _mode = PointerMode.Selecting;
                _marqueeBase = [.. _selectedNodes];
                break;
            default:
                StartPanning(true);
                break;
        }
    }

    /// <summary>Handles the pointer leaving the canvas: hides the port hint.</summary>
    public void PointerExited() => PortHint = null;

    /// <summary>Handles a pointer move.</summary>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    public void PointerMoved(double x, double y)
    {
        var screen = new FlowPoint(x, y);
        switch (_mode)
        {
            case PointerMode.Panning:
                SetViewport(_viewport.PanBy(screen.X - _lastScreen.X, screen.Y - _lastScreen.Y));
                break;
            case PointerMode.DraggingNodes:
                var dx = (screen.X - _pressScreen.X) / Zoom;
                var dy = (screen.Y - _pressScreen.Y) / Zoom;
                foreach (var (id, origin) in _dragOrigins)
                {
                    var vm = FindNodeVm(id)!;
                    vm.X = origin.X + dx;
                    vm.Y = origin.Y + dy;
                }

                UpdateCurves();
                break;
            case PointerMode.Connecting:
                var curve = FlowGeometry.Edge(FlowGeometry.OutputPort(_flow.FindNode(_connectFrom)!, _connectPort), _viewport.ToCanvas(screen));
                // A re-targeted edge follows the pointer itself instead of a second, pending curve.
                if (_retarget is { } retargeted && Edges.FirstOrDefault(e => e.Id == retargeted) is { } moving)
                {
                    moving.Curve = curve;
                }
                else
                {
                    PendingEdge = curve;
                }

                break;
            case PointerMode.Selecting:
                Marquee = FlowRect.FromCorners(_pressScreen, screen);
                var area = FlowRect.FromCorners(_viewport.ToCanvas(_pressScreen), _viewport.ToCanvas(screen));
                SetSelection([.. _marqueeBase.Union(_flow.Nodes.Where(n => area.Intersects(FlowGeometry.Bounds(n))).Select(n => n.Id))], null);
                break;
            case PointerMode.Idle:
                PortHint = HintAt(screen);
                break;
        }

        _lastScreen = screen;
    }

    // The lone "out" port of start, delay and set-variable nodes draws no label: hovering it names it.
    private FlowPortHint? HintAt(FlowPoint screen)
    {
        var canvas = _viewport.ToCanvas(screen);
        for (var i = _flow.Nodes.Count - 1; i >= 0; i--)
        {
            var node = _flow.Nodes[i];
            if (FlowPorts.OutputsOf(node.Kind) is [FlowPorts.Out]
                && FlowGeometry.OutputPort(node, FlowPorts.Out) is var port && Distance(canvas, port) <= FlowGeometry.PortRadius / Zoom)
            {
                return new FlowPortHint(FlowTexts.PortLabel(FlowPorts.Out), _viewport.ToScreen(port));
            }
        }

        return null;
    }

    private static double Distance(FlowPoint a, FlowPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private void StartConnecting(Guid from, string port, Guid? retarget)
    {
        _mode = PointerMode.Connecting;
        _connectFrom = from;
        _connectPort = port;
        _retarget = retarget;
        var check = retarget is { } id ? _flow with { Edges = [.. _flow.Edges.Where(e => e.Id != id)] } : _flow;
        foreach (var n in Nodes)
        {
            n.ConnectHint = n.Id == from ? FlowConnectHint.None
                : FlowValidator.CanConnect(check, from, port, n.Id) ? FlowConnectHint.Target
                : FlowConnectHint.Dimmed;
        }
    }

    private void EndConnecting(double x, double y)
    {
        PendingEdge = null;
        foreach (var n in Nodes)
        {
            n.ConnectHint = FlowConnectHint.None;
        }

        var retarget = _retarget;
        _retarget = null;
        var hit = FlowHitTester.HitTest(_flow, _viewport.ToCanvas(new FlowPoint(x, y)), Zoom);
        if (retarget is { } edgeId)
        {
            var edge = _flow.Edges.FirstOrDefault(e => e.Id == edgeId);
            var others = _flow with { Edges = [.. _flow.Edges.Where(e => e.Id != edgeId)] };
            if (edge is not null && hit.NodeId is { } target && target != edge.To && FlowValidator.CanConnect(others, edge.From, edge.Port, target))
            {
                Commit(_flow with { Edges = [.. _flow.Edges.Select(e => e.Id == edgeId ? e with { To = target } : e)] });
                return;
            }

            // Dropped on its own target, on empty canvas or on a node it cannot reach: the edge stays where it was.
            if (hit.NodeId is { } other && edge is not null && other != edge.To)
            {
                ConnectionRejected?.Invoke(this, EventArgs.Empty);
            }

            UpdateCurves();
            return;
        }

        if (hit.NodeId is not { } to)
        {
            if (!IsReadOnly)
            {
                ConnectionDropped?.Invoke(this, new FlowPoint(x, y));
            }
        }
        else if (FlowValidator.CanConnect(_flow, _connectFrom, _connectPort, to))
        {
            Commit(_flow with { Edges = [.. _flow.Edges, new FlowEdge(Guid.NewGuid(), _connectFrom, _connectPort, to)] });
        }
        else
        {
            ConnectionRejected?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Handles a pointer release.</summary>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    public void PointerReleased(double x, double y)
    {
        PointerMoved(x, y);
        var mode = _mode;
        _mode = PointerMode.Idle;
        switch (mode)
        {
            case PointerMode.Panning:
                var moved = Math.Sqrt(Math.Pow(x - _pressScreen.X, 2) + Math.Pow(y - _pressScreen.Y, 2));
                if (_pressOnBackground && moved < ClickSlop)
                {
                    SetSelection([], null);
                }

                break;
            case PointerMode.DraggingNodes:
                EndDrag();
                break;
            case PointerMode.Connecting:
                EndConnecting(x, y);
                break;
            case PointerMode.Selecting:
                // A modified click without a drag leaves the selection as it was.
                Marquee = null;
                break;
        }
    }

    /// <summary>Handles a mouse wheel notch: zooms by 1.1 per 120 units about the pointer.</summary>
    /// <param name="delta">The wheel delta (120 per notch, positive zooms in).</param>
    /// <param name="x">The horizontal pointer position, in screen pixels.</param>
    /// <param name="y">The vertical pointer position, in screen pixels.</param>
    public void PointerWheel(double delta, double x, double y) =>
        SetViewport(_viewport.ZoomAt(new FlowPoint(x, y), Math.Pow(FlowGeometry.WheelFactor, delta / 120)));

    /// <summary>Handles a key press.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The held modifier keys.</param>
    /// <returns><see langword="true"/> when the canvas handled the key.</returns>
    public bool KeyDown(FlowKey key, FlowModifiers modifiers)
    {
        var control = modifiers.HasFlag(FlowModifiers.Control);
        var alt = modifiers.HasFlag(FlowModifiers.Alt);
        switch (key)
        {
            case FlowKey.Delete:
                return DeleteSelectionCore();
            case FlowKey.Left when !alt:
                return MoveSelection(-FlowGeometry.Grid, 0);
            case FlowKey.Right when !alt:
                return MoveSelection(FlowGeometry.Grid, 0);
            case FlowKey.Up when !alt:
                return MoveSelection(0, -FlowGeometry.Grid);
            case FlowKey.Down when !alt:
                return MoveSelection(0, FlowGeometry.Grid);
            case FlowKey.C when control:
                return Copy();
            case FlowKey.X when control:
                return Cut();
            case FlowKey.V when control:
                return Paste(null);
            case FlowKey.Z when control:
                Undo();
                return true;
            case FlowKey.Y when control:
                Redo();
                return true;
            case FlowKey.A when control:
                SetSelection([.. Nodes.Select(n => n.Id)], null);
                return true;
            case FlowKey.F2 when SelectedNode is not null:
                RenameRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case FlowKey.Zero when control:
                Fit();
                return true;
            case FlowKey.Plus when control:
                ZoomIn();
                return true;
            case FlowKey.Minus when control:
                ZoomOut();
                return true;
            case FlowKey.Tab when Nodes.Count > 0:
                var step = modifiers.HasFlag(FlowModifiers.Shift) ? -1 : 1;
                // With nothing selected, start just outside the list so the first step lands on the first (or last) node.
                var current = _selectedNodes.Count > 0 ? IndexOfNodeVm(_selectedNodes[^1]) : -1;
                if (current < 0 && step < 0)
                {
                    current = 0;
                }

                Select(Nodes[(current + step + Nodes.Count) % Nodes.Count].Id);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Selects one node and brings it into view when it is off screen.</summary>
    /// <param name="nodeId">The node id.</param>
    public void Select(Guid nodeId)
    {
        var node = _flow.FindNode(nodeId);
        if (node is null)
        {
            return;
        }

        SetSelection([nodeId], null);
        if (_width <= 0 || _height <= 0)
        {
            return;
        }

        var b = FlowGeometry.Bounds(node);
        var topLeft = _viewport.ToScreen(new FlowPoint(b.X, b.Y));
        var bottomRight = _viewport.ToScreen(new FlowPoint(b.X + b.Width, b.Y + b.Height));
        if (topLeft.X < 0 || topLeft.Y < 0 || bottomRight.X > _width || bottomRight.Y > _height)
        {
            SetViewport(_viewport with
            {
                OffsetX = _width / 2 - (b.X + b.Width / 2) * Zoom,
                OffsetY = _height / 2 - (b.Y + b.Height / 2) * Zoom,
            });
        }
    }

    /// <summary>Selects one node and brings it into view, at zoom 1 when the canvas is zoomed out below <see cref="RevealZoom"/>.</summary>
    /// <param name="nodeId">The node id.</param>
    public void Reveal(Guid nodeId)
    {
        var node = _flow.FindNode(nodeId);
        if (node is null)
        {
            return;
        }

        if (Zoom >= RevealZoom || _width <= 0 || _height <= 0)
        {
            Select(nodeId);
            return;
        }

        SetSelection([nodeId], null);
        var b = FlowGeometry.Bounds(node);
        SetViewport(new FlowViewport(1, _width / 2 - (b.X + b.Width / 2), _height / 2 - (b.Y + b.Height / 2)));
    }

    /// <summary>Replaces every edge of an output port by one edge to <paramref name="to"/> (none when null), as one undo step.</summary>
    /// <param name="from">The source node id.</param>
    /// <param name="port">The output port.</param>
    /// <param name="to">The target node id, or <see langword="null"/> to unlink the port.</param>
    public void SetLink(Guid from, string port, Guid? to)
    {
        ArgumentNullException.ThrowIfNull(port);
        var kept = _flow.Edges.Where(e => e.From != from || e.Port != port).ToList();
        var next = _flow with { Edges = kept };
        if (to is { } target && FlowValidator.CanConnect(next, from, port, target))
        {
            next = next with { Edges = [.. kept, new FlowEdge(Guid.NewGuid(), from, port, target)] };
        }

        var unchanged = next.Edges.Count == _flow.Edges.Count
            && next.Edges.All(e => _flow.Edges.Any(o => o.From == e.From && o.Port == e.Port && o.To == e.To));
        if (!unchanged)
        {
            Commit(next);
        }
    }

    /// <summary>Clears the run badges, counts and edge states.</summary>
    public void ResetRunState()
    {
        foreach (var n in Nodes)
        {
            n.RunState = FlowNodeRunState.None;
            n.RunCount = 0;
            n.RunDetail = "";
        }

        foreach (var e in Edges)
        {
            e.RunState = FlowEdgeRunState.None;
        }

        _lastTaken.Clear();
        _takenState.Clear();
        RunPhase = FlowRunPhase.Idle;
    }

    /// <summary>Shows a node as running and the edges that led to it as active.</summary>
    /// <param name="nodeId">The node id.</param>
    public void MarkRunning(Guid nodeId)
    {
        RestoreActiveEdges();
        RunPhase = FlowRunPhase.Running;
        foreach (var e in _lastTaken.Where(e => e.To == nodeId))
        {
            e.RunState = FlowEdgeRunState.Active;
        }

        if (FindNodeVm(nodeId) is { } vm)
        {
            vm.RunState = FlowNodeRunState.Running;
        }
    }

    /// <summary>Shows the outcome of a finished step: badge, run count and the taken edges of its port.</summary>
    /// <param name="step">The step result.</param>
    public void MarkStep(FlowStepResult step)
    {
        ArgumentNullException.ThrowIfNull(step);
        RestoreActiveEdges();
        if (FindNodeVm(step.NodeId) is { } vm)
        {
            vm.RunState = step.Outcome switch
            {
                FlowStepOutcome.Passed => FlowNodeRunState.Passed,
                FlowStepOutcome.Failed => FlowNodeRunState.Failed,
                FlowStepOutcome.Error => FlowNodeRunState.Error,
                _ => FlowNodeRunState.Skipped,
            };
            vm.RunCount++;
            vm.RunDetail = RunDetail(vm, step);
        }

        var state = step.Outcome is FlowStepOutcome.Failed or FlowStepOutcome.Error ? FlowEdgeRunState.Failed : FlowEdgeRunState.Taken;
        _lastTaken.Clear();
        foreach (var e in Edges.Where(e => e.From == step.NodeId && e.Port == step.Port))
        {
            e.RunState = state;
            _takenState[e.Id] = state;
            _lastTaken.Add(e);
        }
    }

    /// <summary>Ends the run: settles active edges, the node still running and everything never reached.</summary>
    /// <param name="status">How the run ended.</param>
    public void EndRun(RunStatus status)
    {
        RestoreActiveEdges();
        foreach (var n in Nodes)
        {
            if (n.RunState == FlowNodeRunState.Running)
            {
                n.RunState = status == RunStatus.Failed ? FlowNodeRunState.Error : FlowNodeRunState.Skipped;
            }
            else if (n.RunState == FlowNodeRunState.None)
            {
                n.RunState = FlowNodeRunState.NotReached;
            }
        }

        foreach (var e in Edges.Where(e => e.RunState == FlowEdgeRunState.None))
        {
            e.RunState = FlowEdgeRunState.NotTaken;
        }

        _lastTaken.Clear();
        RunPhase = FlowRunPhase.Finished;
    }

    // "Passed · out · 12 ms", then the first line of the error; the last step of the node wins when it ran several times.
    private static string RunDetail(FlowNodeViewModel vm, FlowStepResult step)
    {
        var line = string.Join(" · ", new[] { vm.RunStateText, step.Port is { } p ? FlowTexts.PortLabel(p) : "", ResponseText.FormatDuration(step.Duration) }.Where(t => t.Length > 0));
        var error = step.Error?.ReplaceLineEndings("\n").Split('\n')[0];
        return string.IsNullOrEmpty(error) ? line : $"{line}\n{error}";
    }

    private void RestoreActiveEdges()
    {
        foreach (var e in Edges.Where(e => e.RunState == FlowEdgeRunState.Active))
        {
            e.RunState = _takenState.GetValueOrDefault(e.Id, FlowEdgeRunState.Taken);
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void AddNode(FlowNodeKind kind)
    {
        if (kind == FlowNodeKind.Start || IsReadOnly)
        {
            return;
        }

        // With one node selected the new node goes one column to its right and follows its first output port when that is still free.
        var from = SelectedNode is { } sel ? _flow.FindNode(sel.Id) : null;
        var p = from is null
            ? FlowGeometry.Snap(_viewport.ToCanvas(new FlowPoint(_width / 2, _height / 2)))
            : FlowGeometry.Snap(new FlowPoint(from.X + FlowGeometry.NodeWidth + AddNodeGap, from.Y));
        Place(kind, p, from);
    }

    /// <summary>Adds a node with its top-left corner at a screen position, unconnected (the "Add node here" of the context menu).</summary>
    /// <param name="kind">The node kind; <see cref="FlowNodeKind.Start"/> is ignored.</param>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    public void AddNodeAt(FlowNodeKind kind, double x, double y)
    {
        if (kind != FlowNodeKind.Start && !IsReadOnly)
        {
            Place(kind, FlowGeometry.Snap(_viewport.ToCanvas(new FlowPoint(x, y))), null);
        }
    }

    /// <summary>Copies the selected nodes (not the start node) two grid steps down-right, without their edges, and selects the copies.</summary>
    public void DuplicateSelection()
    {
        var copies = _flow.Nodes.Where(n => n.Kind != FlowNodeKind.Start && _selectedNodes.Contains(n.Id))
            .Select(n => n with { Id = Guid.NewGuid(), X = n.X + 2 * FlowGeometry.Grid, Y = n.Y + 2 * FlowGeometry.Grid }).ToList();
        if (!IsReadOnly && copies.Count > 0 && Commit(_flow with { Nodes = [.. _flow.Nodes, .. copies] }))
        {
            SetSelection([.. copies.Select(c => c.Id)], null);
        }
    }

    /// <summary>Tells whether <see cref="Arrange"/> can line up the selection: two selected nodes, three for a distribution.</summary>
    /// <param name="arrangement">The arrangement.</param>
    /// <returns><see langword="true"/> when the canvas is editable and enough nodes are selected.</returns>
    public bool CanArrange(FlowArrangement arrangement) =>
        !IsReadOnly && _selectedNodes.Count >= (arrangement is FlowArrangement.DistributeHorizontally or FlowArrangement.DistributeVertically ? 3 : 2);

    /// <summary>Aligns or distributes the selected nodes, as one undo step.</summary>
    /// <param name="arrangement">The arrangement.</param>
    /// <returns><see langword="true"/> when a node moved.</returns>
    public bool Arrange(FlowArrangement arrangement) =>
        CanArrange(arrangement) && MoveNodes(FlowLayout.Arrange([.. _flow.Nodes.Where(n => _selectedNodes.Contains(n.Id))], arrangement));

    /// <summary>Lays the whole flow out in columns by graph depth, start first (<see cref="FlowLayout.Tidy"/>), as one undo step, then fits the view.</summary>
    /// <returns><see langword="true"/> when a node moved.</returns>
    public bool Tidy()
    {
        if (IsReadOnly || !MoveNodes(FlowLayout.Tidy(_flow)))
        {
            return false;
        }

        Fit();
        return true;
    }

    private bool MoveNodes(IReadOnlyDictionary<Guid, FlowPoint> positions)
    {
        var moved = _flow.Nodes.Any(n => positions.TryGetValue(n.Id, out var p) && p != new FlowPoint(n.X, n.Y));
        return moved && Commit(_flow with
        {
            Nodes = [.. _flow.Nodes.Select(n => positions.TryGetValue(n.Id, out var p) ? n with { X = p.X, Y = p.Y } : n)],
        });
    }

    /// <summary>Selects what a context menu request at a screen position points at, as a left click would, and tells what it is.</summary>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    /// <returns>The target kind. A node already in the selection keeps the selection; the empty canvas leaves it unchanged.</returns>
    public FlowContextTarget TargetAt(double x, double y)
    {
        var hit = FlowHitTester.HitTest(_flow, _viewport.ToCanvas(new FlowPoint(x, y)), Zoom);
        switch (hit.Kind)
        {
            case FlowHitKind.Node or FlowHitKind.InputPort or FlowHitKind.OutputPort:
                if (!_selectedNodes.Contains(hit.NodeId!.Value))
                {
                    SetSelection([hit.NodeId.Value], null);
                }

                return FlowContextTarget.Node;
            case FlowHitKind.Edge:
                SetSelection([], hit.EdgeId);
                return FlowContextTarget.Edge;
            default:
                return FlowContextTarget.Background;
        }
    }

    /// <summary>Handles a double click: raises <see cref="NodeActivated"/> when it lands on a node.</summary>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    public void Activate(double x, double y)
    {
        var hit = FlowHitTester.HitTest(_flow, _viewport.ToCanvas(new FlowPoint(x, y)), Zoom);
        if (hit.Kind is FlowHitKind.Node or FlowHitKind.InputPort or FlowHitKind.OutputPort)
        {
            NodeActivated?.Invoke(this, hit.NodeId!.Value);
        }
    }

    /// <summary>Gets where a keyboard-opened context menu appears: the centre of the selected node, else the centre of the view.</summary>
    /// <returns>The position, in screen pixels.</returns>
    public FlowPoint KeyboardContextPoint()
    {
        if (_selectedNodes.Count > 0 && _flow.FindNode(_selectedNodes[^1]) is { } node)
        {
            var b = FlowGeometry.Bounds(node);
            return _viewport.ToScreen(new FlowPoint(b.X + b.Width / 2, b.Y + b.Height / 2));
        }

        return new FlowPoint(_width / 2, _height / 2);
    }

    /// <summary>Adds a node at a screen position and connects it from the output port whose connection was just dropped there, as one undo step.</summary>
    /// <param name="kind">The node kind; <see cref="FlowNodeKind.Start"/> is ignored.</param>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    public void AddConnectedNodeAt(FlowNodeKind kind, double x, double y)
    {
        if (kind != FlowNodeKind.Start && !IsReadOnly && _flow.FindNode(_connectFrom) is { } from)
        {
            Place(kind, FlowGeometry.Snap(_viewport.ToCanvas(new FlowPoint(x, y))), from, _connectPort);
        }
    }

    /// <summary>Copies the selected nodes (never <c>start</c>) and the edges between them to the canvas clipboard.</summary>
    /// <returns><see langword="true"/> when something was copied.</returns>
    public bool Copy()
    {
        var nodes = _flow.Nodes.Where(n => n.Kind != FlowNodeKind.Start && _selectedNodes.Contains(n.Id)).ToList();
        if (nodes.Count == 0)
        {
            return false;
        }

        var ids = nodes.Select(n => n.Id).ToHashSet();
        _clipNodes = nodes;
        _clipEdges = [.. _flow.Edges.Where(e => ids.Contains(e.From) && ids.Contains(e.To))];
        _pasteCount = 0;
        return true;
    }

    /// <summary>Copies the selected nodes, then removes them (one undo step).</summary>
    /// <returns><see langword="true"/> when something was cut.</returns>
    public bool Cut() => !IsReadOnly && Copy() && DeleteSelectionCore();

    /// <summary>Gets a value indicating whether the canvas clipboard holds nodes and the canvas can be edited.</summary>
    public bool CanPaste => !IsReadOnly && _clipNodes.Count > 0;

    /// <summary>Pastes the clipboard as new nodes (new ids, edges between them kept) and selects them, as one undo step.</summary>
    /// <param name="at">Where the top-left corner of the pasted group goes, in screen pixels; <see langword="null"/> offsets it by two more grid steps from the copied nodes on each paste.</param>
    /// <returns><see langword="true"/> when the clipboard was non-empty (the key is handled).</returns>
    public bool Paste(FlowPoint? at)
    {
        if (_clipNodes.Count == 0)
        {
            return false;
        }

        if (!CanPaste)
        {
            return true;
        }

        var step = 2 * FlowGeometry.Grid;
        var (dx, dy) = (step * ++_pasteCount, step * _pasteCount);
        if (at is { } screen)
        {
            var target = FlowGeometry.Snap(_viewport.ToCanvas(screen));
            (dx, dy) = (target.X - _clipNodes.Min(n => n.X), target.Y - _clipNodes.Min(n => n.Y));
        }

        var ids = _clipNodes.ToDictionary(n => n.Id, _ => Guid.NewGuid());
        var nodes = _clipNodes.Select(n => n with { Id = ids[n.Id], X = n.X + dx, Y = n.Y + dy }).ToList();
        var edges = _clipEdges.Select(e => new FlowEdge(Guid.NewGuid(), ids[e.From], e.Port, ids[e.To]));
        if (Commit(_flow with { Nodes = [.. _flow.Nodes, .. nodes], Edges = [.. _flow.Edges, .. edges] }))
        {
            SetSelection([.. nodes.Select(c => c.Id)], null);
        }

        return true;
    }

    private void Place(FlowNodeKind kind, FlowPoint p, FlowNode? from, string? port = null)
    {
        var size = FlowGeometry.NodeHeight(kind);
        for (var i = 0; i < 100 && Overlaps(p, size); i++)
        {
            p = new FlowPoint(p.X, p.Y + FlowGeometry.Grid);
        }

        var node = FlowNode.Create(kind, FlowTexts.KindName(kind), p.X, p.Y);
        var next = _flow with { Nodes = [.. _flow.Nodes, node] };
        // A dropped connection names its port; "Add node" follows the first output port of the selected node when it is still free.
        var link = port ?? (from is not null && FlowPorts.OutputsOf(from.Kind) is [var first, ..]
            && !_flow.Edges.Any(e => e.From == from.Id && e.Port == first) ? first : null);
        if (from is not null && link is not null && FlowValidator.CanConnect(next, from.Id, link, node.Id))
        {
            next = next with { Edges = [.. next.Edges, new FlowEdge(Guid.NewGuid(), from.Id, link, node.Id)] };
        }

        if (Commit(next))
        {
            Select(node.Id);
        }
    }

    private bool Overlaps(FlowPoint p, double height)
    {
        const double Margin = FlowGeometry.Grid;
        return _flow.Nodes.Any(n =>
        {
            var b = FlowGeometry.Bounds(n);
            return p.X < b.X + b.Width + Margin && p.X + FlowGeometry.NodeWidth + Margin > b.X
                && p.Y < b.Y + b.Height + Margin && p.Y + height + Margin > b.Y;
        });
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void DeleteSelection() => DeleteSelectionCore();

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (!CanUndo())
        {
            return;
        }

        _redo.Push(_flow);
        var previous = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _lastCoalesceKey = null;
        SetFlow(previous);
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (!CanRedo())
        {
            return;
        }

        PushUndo(_flow);
        _lastCoalesceKey = null;
        SetFlow(_redo.Pop());
    }

    [RelayCommand]
    private void Fit()
    {
        if (_width <= 0 || _height <= 0)
        {
            return;
        }

        _fitPending = false;
        if (FlowGeometry.ContentBounds(_flow) is { } bounds)
        {
            SetViewport(FlowViewport.Fit(bounds, _width, _height));
            _fitted = true;
        }
    }

    [RelayCommand]
    private void ResetZoom() => SetViewport(_viewport.ResetZoom(_width, _height));

    [RelayCommand]
    private void ZoomIn() => SetViewport(_viewport.ZoomAt(new FlowPoint(_width / 2, _height / 2), ButtonZoomFactor));

    [RelayCommand]
    private void ZoomOut() => SetViewport(_viewport.ZoomAt(new FlowPoint(_width / 2, _height / 2), 1 / ButtonZoomFactor));

    private bool CanEdit() => !IsReadOnly;

    private bool CanUndo() => !IsReadOnly && _undo.Count > 0;

    private bool CanRedo() => !IsReadOnly && _redo.Count > 0;

    private void StartPanning(bool onBackground)
    {
        _mode = PointerMode.Panning;
        _pressOnBackground = onBackground;
    }

    private void PressNode(Guid id, FlowModifiers modifiers)
    {
        if ((modifiers & (FlowModifiers.Control | FlowModifiers.Shift)) != 0)
        {
            var nodes = _selectedNodes.ToList();
            if (!nodes.Remove(id))
            {
                nodes.Add(id);
            }

            SetSelection(nodes, null);
        }
        else if (!_selectedNodes.Contains(id))
        {
            SetSelection([id], null);
        }

        if (IsReadOnly || !_selectedNodes.Contains(id))
        {
            return;
        }

        _mode = PointerMode.DraggingNodes;
        _dragOrigins.Clear();
        foreach (var n in _selectedNodes.Select(_flow.FindNode).OfType<FlowNode>())
        {
            _dragOrigins[n.Id] = new FlowPoint(n.X, n.Y);
        }
    }

    private void EndDrag()
    {
        var moved = new Dictionary<Guid, FlowPoint>();
        foreach (var id in _dragOrigins.Keys)
        {
            var vm = FindNodeVm(id)!;
            var snapped = FlowGeometry.Snap(new FlowPoint(vm.X, vm.Y));
            if (snapped != _dragOrigins[id])
            {
                moved[id] = snapped;
            }
        }

        _dragOrigins.Clear();
        if (moved.Count == 0)
        {
            Sync();
            return;
        }

        Commit(_flow with { Nodes = [.. _flow.Nodes.Select(n => moved.TryGetValue(n.Id, out var p) ? n with { X = p.X, Y = p.Y } : n)] });
    }

    private bool MoveSelection(double dx, double dy)
    {
        if (IsReadOnly || _selectedNodes.Count == 0)
        {
            return false;
        }

        return Commit(_flow with
        {
            Nodes = [.. _flow.Nodes.Select(n => _selectedNodes.Contains(n.Id) ? n with { X = n.X + dx, Y = n.Y + dy } : n)],
        });
    }

    private bool DeleteSelectionCore()
    {
        if (IsReadOnly)
        {
            return false;
        }

        var removed = _flow.Nodes.Where(n => n.Kind != FlowNodeKind.Start && _selectedNodes.Contains(n.Id)).Select(n => n.Id).ToHashSet();
        var edges = _flow.Edges.Where(e => e.Id != _selectedEdge && !removed.Contains(e.From) && !removed.Contains(e.To)).ToList();
        if (removed.Count == 0 && edges.Count == _flow.Edges.Count)
        {
            return false;
        }

        return Commit(_flow with { Nodes = [.. _flow.Nodes.Where(n => !removed.Contains(n.Id))], Edges = edges });
    }

    private bool Commit(FlowDefinition next, string? coalesceKey = null)
    {
        if (IsReadOnly)
        {
            return false;
        }

        if (coalesceKey is null || coalesceKey != _lastCoalesceKey)
        {
            PushUndo(_flow);
        }

        _lastCoalesceKey = coalesceKey;
        _redo.Clear();
        SetFlow(next);
        return true;
    }

    private void PushUndo(FlowDefinition flow)
    {
        _undo.Add(flow);
        if (_undo.Count > UndoLevels)
        {
            _undo.RemoveAt(0);
        }
    }

    private void SetFlow(FlowDefinition flow)
    {
        _flow = flow;
        Sync();
        SetSelection(
            [.. _selectedNodes.Where(id => flow.FindNode(id) is not null)],
            _selectedEdge is { } e && flow.Edges.Any(x => x.Id == e) ? e : null);
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(Definition));
        DefinitionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SetSelection(List<Guid> nodes, Guid? edge)
    {
        if (nodes.SequenceEqual(_selectedNodes) && edge == _selectedEdge)
        {
            return;
        }

        _selectedNodes.Clear();
        _selectedNodes.AddRange(nodes);
        _selectedEdge = edge;
        foreach (var n in Nodes)
        {
            n.IsSelected = _selectedNodes.Contains(n.Id);
        }

        foreach (var e in Edges)
        {
            e.IsSelected = e.Id == edge;
        }

        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(SelectedEdge));
        OnPropertyChanged(nameof(SelectedNodeIds));
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SetViewport(FlowViewport viewport)
    {
        if (viewport == _viewport)
        {
            return;
        }

        _viewport = viewport;
        _fitted = false;
        OnPropertyChanged(nameof(Zoom));
        OnPropertyChanged(nameof(OffsetX));
        OnPropertyChanged(nameof(OffsetY));
        OnPropertyChanged(nameof(ZoomText));
    }

    /// <summary>Brings <see cref="Nodes"/> and <see cref="Edges"/> in line with the flow, reusing the view models of known ids.</summary>
    private void Sync()
    {
        var nodes = _flow.Nodes;
        _issueRows = FlowIssuesViewModel.Compute(_flow, _flows, _requests);
        var issues = _issueRows.Where(r => r.NodeId is not null).ToLookup(r => r.NodeId!.Value);
        var ids = nodes.Select(n => n.Id).ToHashSet();
        for (var i = Nodes.Count - 1; i >= 0; i--)
        {
            if (!ids.Contains(Nodes[i].Id))
            {
                Nodes.RemoveAt(i);
            }
        }

        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var j = IndexOfNodeVm(node.Id);
            if (j >= 0 && Nodes[j].Kind != node.Kind)
            {
                Nodes.RemoveAt(j);
                j = -1;
            }

            if (j < 0)
            {
                Nodes.Insert(i, new FlowNodeViewModel(node.Id, node.Kind) { IsSelected = _selectedNodes.Contains(node.Id) });
            }
            else if (j != i)
            {
                Nodes.Move(j, i);
            }

            var vm = Nodes[i];
            vm.Title = node.Name;
            vm.X = node.X;
            vm.Y = node.Y;
            vm.Summary = FlowTexts.Summary(node, _requests, _flows);
            var own = issues[node.Id].ToList();
            vm.HasError = own.Any(r => r.Severity == FlowIssueSeverity.Error);
            vm.HasWarning = own.Any(r => r.Severity == FlowIssueSeverity.Warning);
            vm.IssueText = string.Join('\n', own.Select(r => r.Text));
        }

        SyncEdges();
    }

    private void SyncEdges()
    {
        var drawable = _flow.Edges.Where(e => _flow.FindNode(e.From) is { } from && _flow.FindNode(e.To) is not null
            && FlowPorts.OutputsOf(from.Kind).Contains(e.Port)).ToList();
        var ids = drawable.ToDictionary(e => e.Id);
        for (var i = Edges.Count - 1; i >= 0; i--)
        {
            var vm = Edges[i];
            if (!ids.TryGetValue(vm.Id, out var e) || e.From != vm.From || e.Port != vm.Port || e.To != vm.To)
            {
                Edges.RemoveAt(i);
            }
        }

        for (var i = 0; i < drawable.Count; i++)
        {
            var edge = drawable[i];
            var j = IndexOfEdgeVm(edge.Id);
            if (j < 0)
            {
                Edges.Insert(i, new FlowEdgeViewModel(edge.Id, edge.From, edge.Port, edge.To) { IsSelected = edge.Id == _selectedEdge });
            }
            else if (j != i)
            {
                Edges.Move(j, i);
            }

            Edges[i].AccessibleName = Strings.FlowsEdgeName(_flow.FindNode(edge.From)!.Name, FlowTexts.PortLabel(edge.Port), _flow.FindNode(edge.To)!.Name);
        }

        UpdateCurves();
    }

    /// <summary>Recomputes every edge curve from the node view models' live positions.</summary>
    private void UpdateCurves()
    {
        foreach (var e in Edges)
        {
            var from = LiveNode(e.From);
            var to = LiveNode(e.To);
            e.Curve = FlowGeometry.Edge(FlowGeometry.OutputPort(from, e.Port), FlowGeometry.InputPort(to));
        }
    }

    private FlowNode LiveNode(Guid id)
    {
        var vm = FindNodeVm(id)!;
        return _flow.FindNode(id)! with { X = vm.X, Y = vm.Y };
    }

    private FlowNodeViewModel? FindNodeVm(Guid id) => Nodes.FirstOrDefault(n => n.Id == id);

    private int IndexOfNodeVm(Guid id)
    {
        for (var i = 0; i < Nodes.Count; i++)
        {
            if (Nodes[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private int IndexOfEdgeVm(Guid id)
    {
        for (var i = 0; i < Edges.Count; i++)
        {
            if (Edges[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
