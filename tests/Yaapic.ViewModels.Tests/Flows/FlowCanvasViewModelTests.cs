using Yaapic.Core.Flows;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowCanvasViewModelTests
{
    // Start at (40, 120): out port at (240, 172). Request at (300, 120): body 300..500 x 120..208, input (300, 140), out (500, 172).
    private static readonly FlowNode Start = new(Guid.NewGuid(), FlowNodeKind.Start, "Start", 40, 120);
    private static readonly FlowNode Login = new(Guid.NewGuid(), FlowNodeKind.Request, "Login", 300, 120);

    private readonly Resolver _requests = new();
    private readonly FlowCanvasViewModel _vm;

    public FlowCanvasViewModelTests() => _vm = new FlowCanvasViewModel(_requests);

    private static FlowDefinition Flow(params FlowEdge[] edges) => new(Guid.NewGuid(), "Checkout", [], [Start, Login], edges);

    private static FlowEdge Edge(FlowNode from, string port, FlowNode to) => new(Guid.NewGuid(), from.Id, port, to.Id);

    private FlowViewport Viewport => new(_vm.Zoom, _vm.OffsetX, _vm.OffsetY);

    private FlowNodeViewModel Node(Guid id) => _vm.Nodes.Single(n => n.Id == id);

    /// <summary>Zooms to 2 about the screen origin, so screen = canvas × 2.</summary>
    private void ZoomTo2() => _vm.PointerWheel(120 * 20, 0, 0);

    private void Click(double x, double y, FlowModifiers m = FlowModifiers.None)
    {
        _vm.PointerPressed(x, y, FlowPointerButton.Left, m);
        _vm.PointerReleased(x, y);
    }

    private void Drag(double x0, double y0, double x1, double y1, FlowPointerButton button = FlowPointerButton.Left)
    {
        _vm.PointerPressed(x0, y0, button, FlowModifiers.None);
        _vm.PointerMoved((x0 + x1) / 2, (y0 + y1) / 2);
        _vm.PointerMoved(x1, y1);
        _vm.PointerReleased(x1, y1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Dragging_from_an_output_port_onto_a_node_adds_the_edge(double zoom)
    {
        _vm.Load(Flow());
        if (zoom == 2)
        {
            ZoomTo2();
        }

        var changes = 0;
        _vm.DefinitionChanged += (_, _) => changes++;
        _vm.PointerPressed(240 * zoom, 172 * zoom, FlowPointerButton.Left, FlowModifiers.None);
        _vm.PointerMoved(280 * zoom, 160 * zoom);
        Assert.Equal(new FlowPoint(280, 160), _vm.PendingEdge!.Value.P3);
        _vm.PointerReleased(400 * zoom, 180 * zoom);

        var edge = Assert.Single(_vm.Definition.Edges);
        Assert.Equal((Start.Id, FlowPorts.Out, Login.Id), (edge.From, edge.Port, edge.To));
        Assert.Null(_vm.PendingEdge);
        Assert.Equal(1, changes);
        Assert.Single(_vm.Edges);
        Assert.Equal(Strings.FlowsEdgeName("Start", Strings.FlowsPortOut, "Login"), _vm.Edges[0].AccessibleName);
    }

    [Fact]
    public void A_connection_onto_start_or_a_duplicate_is_refused()
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));

        Drag(500, 172, 100, 140);
        Drag(240, 172, 400, 180);
        Drag(240, 172, 700, 600);

        Assert.Single(_vm.Definition.Edges);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Dragging_a_node_follows_the_pointer_and_snaps_on_release_as_one_undo_step(double zoom)
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        if (zoom == 2)
        {
            ZoomTo2();
        }

        _vm.PointerPressed(400 * zoom, 180 * zoom, FlowPointerButton.Left, FlowModifiers.None);
        _vm.PointerMoved(433 * zoom, 207 * zoom);
        var vm = Node(Login.Id);
        Assert.Equal((333d, 147d), (vm.X, vm.Y), new PointComparer());
        Assert.Equal(new FlowPoint(333, 167), _vm.Edges[0].Curve.P3, new FlowPointComparer());
        Assert.Equal(Login, _vm.Definition.FindNode(Login.Id));

        _vm.PointerReleased(433 * zoom, 207 * zoom);

        Assert.Same(vm, Node(Login.Id));
        Assert.Equal((340d, 140d), (vm.X, vm.Y));
        Assert.Equal((340d, 140d), (_vm.Definition.FindNode(Login.Id)!.X, _vm.Definition.FindNode(Login.Id)!.Y));
        Assert.Equal(new FlowPoint(340, 160), _vm.Edges[0].Curve.P3);

        _vm.UndoCommand.Execute(null);
        Assert.Equal((300d, 120d), (vm.X, vm.Y));
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void Click_selects_control_click_toggles_and_a_background_click_clears()
    {
        _vm.Load(Flow());
        var selections = 0;
        _vm.SelectionChanged += (_, _) => selections++;

        Click(400, 150);
        Assert.Equal(Login.Id, _vm.SelectedNode?.Id);
        Assert.True(Node(Login.Id).IsSelected);

        Click(100, 130, FlowModifiers.Control);
        Assert.Equal([Login.Id, Start.Id], _vm.SelectedNodeIds);
        Assert.Null(_vm.SelectedNode);

        Click(400, 150, FlowModifiers.Shift);
        Assert.Equal(Start.Id, _vm.SelectedNode?.Id);
        Assert.False(Node(Login.Id).IsSelected);

        Click(700, 600);
        Assert.Empty(_vm.SelectedNodeIds);
        Assert.Equal(4, selections);
        Assert.Single(_vm.Definition.Nodes, n => n.Id == Login.Id && n.X == 300);
    }

    [Fact]
    public void Clicking_an_edge_selects_it()
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        var mid = _vm.Edges[0].Curve.At(0.5);

        Click(mid.X, mid.Y);

        Assert.Same(_vm.Edges[0], _vm.SelectedEdge);
        Assert.True(_vm.Edges[0].IsSelected);
    }

    [Fact]
    public void Panning_moves_the_offset_and_keeps_the_selection()
    {
        _vm.Load(Flow());
        Click(400, 150);

        Drag(700, 600, 750, 650);
        Drag(10, 10, 30, 0, FlowPointerButton.Middle);

        Assert.Equal((70d, 40d), (_vm.OffsetX, _vm.OffsetY));
        Assert.Equal(Login.Id, _vm.SelectedNode?.Id);
    }

    [Fact]
    public void The_wheel_zooms_about_the_pointer()
    {
        _vm.Load(Flow());
        _vm.PointerWheel(240, 400, 300);

        Assert.Equal(1.21, _vm.Zoom, 6);
        Assert.Equal("121 %", _vm.ZoomText);
        // The canvas point under the pointer stays there: (400 - offset) / zoom = 400.
        Assert.Equal(400, (400 - _vm.OffsetX) / _vm.Zoom, 6);
        Assert.Equal(300, (300 - _vm.OffsetY) / _vm.Zoom, 6);
    }

    [Fact]
    public void Delete_keeps_start_and_removes_the_edges_of_deleted_nodes()
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        Click(400, 150);
        Click(100, 130, FlowModifiers.Control);

        Assert.True(_vm.KeyDown(FlowKey.Delete, FlowModifiers.None));

        Assert.Equal([Start.Id], _vm.Definition.Nodes.Select(n => n.Id));
        Assert.Empty(_vm.Definition.Edges);
        Assert.Empty(_vm.Edges);
        Assert.Equal(Start.Id, _vm.SelectedNode?.Id);
        Assert.False(_vm.KeyDown(FlowKey.Delete, FlowModifiers.None));
    }

    [Fact]
    public void Delete_removes_the_selected_edge()
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        var mid = _vm.Edges[0].Curve.At(0.5);
        Click(mid.X, mid.Y);

        _vm.DeleteSelectionCommand.Execute(null);

        Assert.Empty(_vm.Definition.Edges);
        Assert.Equal(2, _vm.Definition.Nodes.Count);
        Assert.Null(_vm.SelectedEdge);
    }

    [Fact]
    public void Arrows_move_the_selected_nodes_by_one_grid_step()
    {
        _vm.Load(Flow());
        Click(400, 150);

        Assert.True(_vm.KeyDown(FlowKey.Right, FlowModifiers.None));
        Assert.True(_vm.KeyDown(FlowKey.Down, FlowModifiers.None));
        _vm.KeyDown(FlowKey.Down, FlowModifiers.None);
        _vm.KeyDown(FlowKey.Left, FlowModifiers.None);
        _vm.KeyDown(FlowKey.Up, FlowModifiers.None);

        Assert.Equal((300d, 140d), (_vm.Definition.FindNode(Login.Id)!.X, _vm.Definition.FindNode(Login.Id)!.Y));
        Assert.Equal(140, Node(Login.Id).Y);
    }

    [Fact]
    public void Undo_and_redo_walk_across_add_move_connect_and_delete()
    {
        _vm.Load(Flow());
        var states = new List<FlowDefinition> { _vm.Definition };

        _vm.AddNodeCommand.Execute(FlowNodeKind.End);
        states.Add(_vm.Definition);
        _vm.KeyDown(FlowKey.Right, FlowModifiers.None);
        states.Add(_vm.Definition);
        Drag(240, 172, 400, 180);
        states.Add(_vm.Definition);
        Click(400, 150);
        _vm.KeyDown(FlowKey.Delete, FlowModifiers.None);
        states.Add(_vm.Definition);
        Assert.Equal(5, states.Distinct().Count());

        for (var i = states.Count - 2; i >= 0; i--)
        {
            Assert.True(_vm.KeyDown(FlowKey.Z, FlowModifiers.Control));
            Assert.Same(states[i], _vm.Definition);
        }

        Assert.False(_vm.UndoCommand.CanExecute(null));
        for (var i = 1; i < states.Count; i++)
        {
            _vm.KeyDown(FlowKey.Y, FlowModifiers.Control);
            Assert.Same(states[i], _vm.Definition);
        }

        Assert.False(_vm.RedoCommand.CanExecute(null));
        _vm.UndoCommand.Execute(null);
        Assert.True(_vm.RedoCommand.CanExecute(null));
        _vm.KeyDown(FlowKey.Tab, FlowModifiers.None);
        _vm.KeyDown(FlowKey.Up, FlowModifiers.None);
        Assert.False(_vm.RedoCommand.CanExecute(null));
    }

    [Fact]
    public void Apply_with_the_same_coalesce_key_is_one_undo_step()
    {
        var flow = Flow();
        _vm.Load(flow);

        _vm.Apply(_vm.Definition with { Name = "C" }, "name");
        _vm.Apply(_vm.Definition with { Name = "Ch" }, "name");
        _vm.Apply(_vm.Definition with { Name = "Che" }, "name");
        _vm.Apply(_vm.Definition with { Name = "Chec" }, "other");

        _vm.UndoCommand.Execute(null);
        Assert.Equal("Che", _vm.Definition.Name);
        _vm.UndoCommand.Execute(null);
        Assert.Same(flow, _vm.Definition);
    }

    [Fact]
    public void Tab_selects_the_next_node_and_wraps()
    {
        _vm.Load(Flow());

        _vm.KeyDown(FlowKey.Tab, FlowModifiers.None);
        Assert.Equal(Start.Id, _vm.SelectedNode?.Id);
        _vm.KeyDown(FlowKey.Tab, FlowModifiers.None);
        Assert.Equal(Login.Id, _vm.SelectedNode?.Id);
        _vm.KeyDown(FlowKey.Tab, FlowModifiers.None);
        Assert.Equal(Start.Id, _vm.SelectedNode?.Id);
        _vm.KeyDown(FlowKey.Tab, FlowModifiers.Shift);
        Assert.Equal(Login.Id, _vm.SelectedNode?.Id);
    }

    [Fact]
    public void AddNode_places_the_node_at_the_centre_and_avoids_an_occupied_position()
    {
        _vm.Load(Flow());
        _vm.SetViewportSize(800, 600);
        var centre = FlowGeometry.Snap(new FlowPoint((400 - _vm.OffsetX) / _vm.Zoom, (300 - _vm.OffsetY) / _vm.Zoom));

        _vm.AddNodeCommand.Execute(FlowNodeKind.Delay);
        _vm.PointerPressed(5, 5, FlowPointerButton.Left, FlowModifiers.None); // a selected node would anchor the next one
        _vm.PointerReleased(5, 5);
        _vm.AddNodeCommand.Execute(FlowNodeKind.Delay);
        _vm.AddNodeCommand.Execute(FlowNodeKind.Start);

        var added = _vm.Definition.Nodes.Skip(2).ToList();
        Assert.Equal(2, added.Count);
        Assert.Equal((centre.X, 240), (added[0].X, added[0].Y)); // the centre overlaps the request node, so it moves down
        Assert.True(added[1].Y > added[0].Y);
        Assert.Equal(Strings.FlowsKindDelay, added[1].Name);
        Assert.Equal(added[1].Id, _vm.SelectedNode?.Id);
    }

    [Fact]
    public void SetLink_replaces_the_edges_of_a_port()
    {
        var end = new FlowNode(Guid.NewGuid(), FlowNodeKind.End, "End", 600, 120);
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login), Edge(Start, FlowPorts.Out, Login) with { To = end.Id }) with
        {
            Nodes = [Start, Login, end],
        });

        _vm.SetLink(Start.Id, FlowPorts.Out, end.Id);
        var edge = Assert.Single(_vm.Definition.Edges);
        Assert.Equal(end.Id, edge.To);

        _vm.SetLink(Start.Id, FlowPorts.Out, null);
        Assert.Empty(_vm.Definition.Edges);
        _vm.UndoCommand.Execute(null);
        Assert.Single(_vm.Definition.Edges);
    }

    [Fact]
    public void Summaries_follow_the_kind_and_a_missing_request_warns()
    {
        var request = HttpRequestDefinition.Create("Login") with { Method = HttpMethodKind.Post };
        var gone = Guid.NewGuid();
        _requests.Items[request.Id] = new RunItem(request, "");
        FlowNode N(FlowNodeKind kind) => FlowNode.Create(kind, kind.ToString(), 0, 0);
        var nodes = new[]
        {
            N(FlowNodeKind.Start),
            N(FlowNodeKind.Request) with { RequestId = request.Id },
            N(FlowNodeKind.Request) with { RequestId = gone },
            N(FlowNodeKind.Script) with { Script = new ScriptBlock(ScriptLanguage.Lua, "x()") },
            N(FlowNodeKind.Script),
            N(FlowNodeKind.Condition) with
            {
                Checks = [new FlowCheck("status", "", "equals", "1", false, "off"), new FlowCheck("status", "", "equals", "200", true, "ok"),
                    new FlowCheck("status", "", "equals", "201")],
            },
            N(FlowNodeKind.Assert) with { Checks = [new FlowCheck("status", "", "lessThan", "400", true, "fine")] },
            N(FlowNodeKind.ForEach) with { ForEach = new FlowForEach("body", "items") },
            N(FlowNodeKind.Delay) with { DelayMs = 500 },
            N(FlowNodeKind.SetVariable) with { Assignments = [new FlowAssignment("token", "body", "t"), new FlowAssignment("id", "body", "i")] },
            N(FlowNodeKind.End),
        };
        _vm.Load(new FlowDefinition(Guid.NewGuid(), "f", [], nodes, []));

        Assert.Equal(
            ["", "POST Login", Strings.FlowsMissingRequest, "Lua", "JavaScript", "ok (+1)", "fine", "body items", "500 ms", "token (+1)", ""],
            _vm.Nodes.Select(n => n.Summary));
        Assert.True(_vm.Nodes[2].HasWarning);
        Assert.Contains(Strings.FlowsIssueRequestNotFound(_vm.Nodes[2].Title), _vm.Nodes[2].IssueText);
        Assert.Equal(Strings.FlowsNodeName(Strings.FlowsKindRequest, "Request"), _vm.Nodes[1].AccessibleName);
        Assert.Equal([Strings.FlowsPortOut, Strings.FlowsPortError], _vm.Nodes[1].Ports.Where(p => p.IsOutput).Select(p => p.Label));
        Assert.Equal([""], _vm.Nodes[0].Ports.Select(p => p.Label));

        var resolver = new Resolver();
        resolver.Items[gone] = new RunItem(HttpRequestDefinition.Create("Back"), "");
        _vm.SetRequests(resolver);
        Assert.Equal("GET Back", _vm.Nodes[2].Summary);
        Assert.DoesNotContain(Strings.FlowsIssueRequestNotFound(_vm.Nodes[2].Title), _vm.Nodes[2].IssueText);
    }

    private static FlowStepResult StepOf(FlowNode node, FlowStepOutcome outcome, string? port) =>
        new(0, node.Id, node.Name, node.Kind, outcome, port, TimeSpan.Zero, null, [], [], null);

    private void ScriptedRun(FlowNode end, FlowEdge[] edges)
    {
        _vm.Load(new FlowDefinition(Guid.NewGuid(), "Run", [], [Start, Login, Cond, end], edges));
    }

    private static readonly FlowNode Cond = new(Guid.NewGuid(), FlowNodeKind.Condition, "Cond", 600, 120);

    [Fact]
    public void A_scripted_run_gives_the_node_and_edge_states_with_one_active_edge()
    {
        var end = new FlowNode(Guid.NewGuid(), FlowNodeKind.End, "End", 900, 120);
        FlowEdge[] edges = [Edge(Start, FlowPorts.Out, Login), Edge(Login, FlowPorts.Out, Cond), Edge(Cond, FlowPorts.True, end), Edge(Cond, FlowPorts.False, Login)];
        ScriptedRun(end, edges);
        Assert.Equal(FlowRunPhase.Idle, _vm.RunPhase);

        _vm.MarkRunning(Start.Id);
        Assert.Equal(FlowRunPhase.Running, _vm.RunPhase);
        Assert.DoesNotContain(_vm.Edges, e => e.RunState == FlowEdgeRunState.Active);
        _vm.MarkStep(StepOf(Start, FlowStepOutcome.Passed, FlowPorts.Out));
        Assert.Equal(FlowEdgeRunState.Taken, _vm.Edges[0].RunState);
        _vm.MarkRunning(Login.Id);
        Assert.Equal(FlowEdgeRunState.Active, _vm.Edges[0].RunState);
        Assert.Equal(FlowNodeRunState.Running, Node(Login.Id).RunState);
        _vm.MarkStep(StepOf(Login, FlowStepOutcome.Passed, FlowPorts.Out));
        Assert.Equal(FlowEdgeRunState.Taken, _vm.Edges[0].RunState);
        _vm.MarkRunning(Cond.Id);
        Assert.Single(_vm.Edges, e => e.RunState == FlowEdgeRunState.Active);
        _vm.MarkStep(StepOf(Cond, FlowStepOutcome.Failed, FlowPorts.False));
        Assert.Equal(FlowEdgeRunState.Failed, _vm.Edges[3].RunState);
        Assert.Equal(FlowEdgeRunState.None, _vm.Edges[2].RunState);

        // The loop back re-runs Login: the last taken state wins and the count grows.
        _vm.MarkRunning(Login.Id);
        Assert.Equal(FlowEdgeRunState.Active, _vm.Edges[3].RunState);
        _vm.MarkStep(StepOf(Login, FlowStepOutcome.Passed, FlowPorts.Out));
        Assert.Equal(FlowEdgeRunState.Taken, _vm.Edges[1].RunState);
        Assert.Equal(FlowEdgeRunState.Failed, _vm.Edges[3].RunState);
        Assert.Equal("×2", Node(Login.Id).RunCountText);

        _vm.EndRun(RunStatus.Completed);
        Assert.Equal(FlowRunPhase.Finished, _vm.RunPhase);
        Assert.Equal(FlowNodeRunState.NotReached, Node(end.Id).RunState);
        Assert.Equal(FlowEdgeRunState.NotTaken, _vm.Edges[2].RunState);
        Assert.Equal(FlowEdgeRunState.Taken, _vm.Edges[0].RunState);

        _vm.Load(_vm.Definition);
        Assert.Equal(FlowRunPhase.Idle, _vm.RunPhase);
        Assert.All(_vm.Nodes, n => Assert.Equal(FlowNodeRunState.None, n.RunState));
        Assert.All(_vm.Edges, e => Assert.Equal(FlowEdgeRunState.None, e.RunState));
    }

    [Theory]
    [InlineData(RunStatus.Canceled, FlowNodeRunState.Skipped)]
    [InlineData(RunStatus.Stopped, FlowNodeRunState.Skipped)]
    [InlineData(RunStatus.Failed, FlowNodeRunState.Error)]
    public void EndRun_settles_the_running_node_and_active_edge(RunStatus status, FlowNodeRunState expected)
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        _vm.MarkRunning(Start.Id);
        _vm.MarkStep(StepOf(Start, FlowStepOutcome.Passed, FlowPorts.Out));
        _vm.MarkRunning(Login.Id);

        _vm.EndRun(status);

        Assert.Equal(expected, Node(Login.Id).RunState);
        Assert.Equal(FlowEdgeRunState.Taken, _vm.Edges[0].RunState);
        _vm.ResetRunState();
        Assert.Equal(FlowRunPhase.Idle, _vm.RunPhase);
        Assert.Equal(FlowEdgeRunState.None, _vm.Edges[0].RunState);
    }

    [Fact]
    public void IsRunAnimated_and_the_run_notifications_follow_the_phase_and_reduced_motion()
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        var changed = new List<string?>();
        _vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var edgeChanged = new List<string?>();
        _vm.Edges[0].PropertyChanged += (_, e) => edgeChanged.Add(e.PropertyName);
        var nodeChanged = new List<string?>();
        Node(Start.Id).PropertyChanged += (_, e) => nodeChanged.Add(e.PropertyName);

        Assert.False(_vm.IsRunAnimated);
        _vm.MarkRunning(Start.Id);
        Assert.True(_vm.IsRunAnimated);
        _vm.ReduceMotion = true;
        Assert.False(_vm.IsRunAnimated);
        _vm.ReduceMotion = false;
        _vm.MarkStep(StepOf(Start, FlowStepOutcome.Passed, FlowPorts.Out));
        _vm.EndRun(RunStatus.Completed);
        Assert.False(_vm.IsRunAnimated);

        Assert.Contains(nameof(FlowCanvasViewModel.RunPhase), changed);
        Assert.Contains(nameof(FlowCanvasViewModel.IsRunAnimated), changed);
        Assert.Contains(nameof(FlowEdgeViewModel.RunState), edgeChanged);
        Assert.Contains(nameof(FlowEdgeViewModel.IsTaken), edgeChanged);
        Assert.Contains(nameof(FlowEdgeViewModel.RunStateText), edgeChanged);
        Assert.Contains(nameof(FlowNodeViewModel.RunStateText), nodeChanged);
    }

    [Fact]
    public void Run_state_texts_are_localized()
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        Assert.Equal("", Node(Start.Id).RunStateText);
        Assert.Equal("", _vm.Edges[0].RunStateText);
        Assert.Equal("Running", Strings.FlowsRunRunning);
        Assert.Equal("Not reached", Strings.FlowsRunNotReached);
        Assert.Equal("Taken after a failure", Strings.FlowsRunTakenAfterFailure);
        _vm.MarkRunning(Start.Id);
        Assert.Equal("Running", Node(Start.Id).RunStateText);
        _vm.EndRun(RunStatus.Completed);
        Assert.Equal("Skipped", Node(Start.Id).RunStateText);
        Assert.Equal("Not reached", Node(Login.Id).RunStateText);
        Assert.Equal("Not taken", _vm.Edges[0].RunStateText);
    }

    [Fact]
    public void MarkStep_sets_the_state_the_count_and_the_taken_edges()
    {
        _vm.Load(Flow(Edge(Start, FlowPorts.Out, Login)));
        FlowStepResult Step(FlowNode node, FlowStepOutcome outcome, string? port) =>
            new(0, node.Id, node.Name, node.Kind, outcome, port, TimeSpan.Zero, null, [], [], null);

        _vm.MarkRunning(Start.Id);
        Assert.Equal(FlowNodeRunState.Running, Node(Start.Id).RunState);
        _vm.MarkStep(Step(Start, FlowStepOutcome.Passed, FlowPorts.Out));
        _vm.MarkStep(Step(Login, FlowStepOutcome.Error, FlowPorts.Error));
        _vm.MarkStep(Step(Login, FlowStepOutcome.Failed, FlowPorts.Error));

        Assert.Equal(FlowNodeRunState.Passed, Node(Start.Id).RunState);
        Assert.Equal(FlowNodeRunState.Failed, Node(Login.Id).RunState);
        Assert.Equal("", Node(Start.Id).RunCountText);
        Assert.Equal("×2", Node(Login.Id).RunCountText);
        Assert.True(_vm.Edges[0].IsTaken);
        Assert.Equal(FlowEdgeRunState.Taken, _vm.Edges[0].RunState);

        _vm.ResetRunState();
        Assert.Equal(FlowNodeRunState.None, Node(Login.Id).RunState);
        Assert.Equal(0, Node(Login.Id).RunCount);
        Assert.False(_vm.Edges[0].IsTaken);
    }

    [Fact]
    public void Read_only_refuses_edits_but_pans_zooms_and_selects()
    {
        var flow = Flow(Edge(Start, FlowPorts.Out, Login));
        _vm.Load(flow);
        _vm.IsReadOnly = true;

        Drag(400, 180, 460, 240);
        Drag(500, 172, 100, 140);
        Assert.False(_vm.KeyDown(FlowKey.Delete, FlowModifiers.None));
        Assert.False(_vm.KeyDown(FlowKey.Right, FlowModifiers.None));
        _vm.Apply(flow with { Name = "x" });
        _vm.SetLink(Start.Id, FlowPorts.Out, null);
        Assert.False(_vm.AddNodeCommand.CanExecute(FlowNodeKind.End));
        Assert.False(_vm.DeleteSelectionCommand.CanExecute(null));

        Assert.Same(flow, _vm.Definition);
        Assert.Equal(300, Node(Login.Id).X);
        Assert.Equal(Login.Id, _vm.SelectedNode?.Id);

        Drag(700, 600, 720, 610);
        Assert.Equal((20d, 10d), (_vm.OffsetX, _vm.OffsetY));
        _vm.PointerWheel(120, 0, 0);
        Assert.Equal(1.1, _vm.Zoom, 6);
    }

    [Fact]
    public void Load_fits_once_the_viewport_size_is_known()
    {
        _vm.Load(Flow());
        Assert.Equal(1, _vm.Zoom);

        _vm.SetViewportSize(400, 300);

        Assert.Equal(FlowViewport.Fit(FlowGeometry.ContentBounds(_vm.Definition)!.Value, 400, 300).Zoom, _vm.Zoom);
        Assert.True(_vm.Zoom < 1);
    }

    [Fact]
    public void Fit_shows_the_control_points_of_a_backward_edge()
    {
        var left = FlowNode.Create(FlowNodeKind.Delay, "l", 0, 0);
        var right = FlowNode.Create(FlowNodeKind.Delay, "r", 800, 300);
        var edge = new FlowEdge(Guid.NewGuid(), right.Id, FlowPorts.Out, left.Id);
        _vm.Load(new FlowDefinition(Guid.NewGuid(), "f", [], [left, right], [edge]));

        _vm.SetViewportSize(400, 300);

        var curve = FlowGeometry.Edge(FlowGeometry.OutputPort(right, FlowPorts.Out), FlowGeometry.InputPort(left));
        foreach (var p in new[] { curve.P0, curve.P1, curve.P2, curve.P3 })
        {
            var s = Viewport.ToScreen(p);
            Assert.InRange(s.X, 0, 400);
            Assert.InRange(s.Y, 0, 300);
        }
    }

    [Fact]
    public void Added_nodes_do_not_overlap()
    {
        _vm.Load(Flow());
        _vm.SetViewportSize(800, 600);
        for (var i = 0; i < 3; i++)
        {
            _vm.AddNodeCommand.Execute(FlowNodeKind.Delay);
        }

        var rects = _vm.Definition.Nodes.Select(FlowGeometry.Bounds).ToList();
        for (var i = 0; i < rects.Count; i++)
        {
            for (var j = i + 1; j < rects.Count; j++)
            {
                var (a, b) = (rects[i], rects[j]);
                Assert.False(a.X < b.X + b.Width && a.X + a.Width > b.X && a.Y < b.Y + b.Height && a.Y + a.Height > b.Y);
            }
        }
    }

    [Fact]
    public void Shrinking_the_height_keeps_the_centre_point()
    {
        _vm.Load(Flow());
        _vm.SetViewportSize(800, 600);
        _vm.PointerPressed(10, 10, FlowPointerButton.Middle, FlowModifiers.None);
        _vm.PointerMoved(-500, 10);
        _vm.PointerReleased(-500, 10);
        var before = Viewport.ToCanvas(new FlowPoint(400, 300));

        _vm.SetViewportSize(800, 400);

        var after = Viewport.ToCanvas(new FlowPoint(400, 200));
        Assert.Equal(before.X, after.X, 6);
        Assert.Equal(before.Y, after.Y, 6);
    }

    [Fact]
    public void Shrinking_the_height_refits_when_a_visible_node_would_be_hidden()
    {
        _vm.Load(Flow());
        _vm.SetViewportSize(800, 600);
        var fitted = Viewport;

        _vm.SetViewportSize(800, 60);

        Assert.NotEqual(fitted.Zoom, Viewport.Zoom);
        var bottom = Viewport.ToScreen(new FlowPoint(0, FlowGeometry.ContentBounds(_vm.Definition)!.Value.Y + FlowGeometry.ContentBounds(_vm.Definition)!.Value.Height)).Y;
        Assert.True(bottom <= 60);
    }

    private FlowDefinition Wide(out FlowNode far)
    {
        var near = FlowNode.Create(FlowNodeKind.Delay, "n", 0, 0);
        far = FlowNode.Create(FlowNodeKind.Delay, "f", 2000, 1000);
        return new FlowDefinition(Guid.NewGuid(), "f", [], [near, far], []);
    }

    private static FlowPoint Centre(FlowNode n)
    {
        var b = FlowGeometry.Bounds(n);
        return new FlowPoint(b.X + b.Width / 2, b.Y + b.Height / 2);
    }

    [Fact]
    public void Reveal_zooms_to_one_and_centres_the_node_when_zoomed_out()
    {
        _vm.Load(Wide(out var far));
        _vm.SetViewportSize(800, 600);
        Assert.True(_vm.Zoom < FlowCanvasViewModel.RevealZoom);

        _vm.Reveal(far.Id);

        Assert.Equal(1, _vm.Zoom);
        var s = Viewport.ToScreen(Centre(far));
        Assert.Equal(400, s.X, 6);
        Assert.Equal(300, s.Y, 6);
        Assert.Equal(far.Id, _vm.SelectedNode!.Id);
    }

    [Fact]
    public void Reveal_does_not_move_a_visible_node_at_zoom_one_and_pans_an_off_screen_one()
    {
        var a = FlowNode.Create(FlowNodeKind.Delay, "a", 100, 100);
        var b = FlowNode.Create(FlowNodeKind.Delay, "b", 3000, 100);
        _vm.Load(new FlowDefinition(Guid.NewGuid(), "f", [], [a, b], []));
        _vm.SetViewportSize(800, 600);
        _vm.ZoomInCommand.Execute(null);
        _vm.ResetZoomCommand.Execute(null);
        Assert.Equal(1, _vm.Zoom);
        _vm.Reveal(a.Id);
        var before = Viewport;
        _vm.Reveal(a.Id);
        Assert.Equal(before, Viewport);

        _vm.Reveal(b.Id);

        Assert.Equal(1, _vm.Zoom);
        Assert.Equal(400, Viewport.ToScreen(Centre(b)).X, 6);
    }

    [Fact]
    public void A_fitted_flow_refits_on_a_taller_viewport_but_a_panned_one_keeps_its_view()
    {
        _vm.Load(Wide(out _));
        _vm.SetViewportSize(800, 300);
        var small = _vm.Zoom;
        _vm.SetViewportSize(800, 900);
        Assert.True(_vm.Zoom > small);

        _vm.PointerPressed(10, 10, FlowPointerButton.Middle, FlowModifiers.None);
        _vm.PointerMoved(60, 10);
        _vm.PointerReleased(60, 10);
        var panned = _vm.Zoom;
        var centre = Viewport.ToCanvas(new FlowPoint(400, 450));
        _vm.SetViewportSize(800, 1200);

        Assert.Equal(panned, _vm.Zoom);
        var after = Viewport.ToCanvas(new FlowPoint(400, 600));
        Assert.Equal(centre.Y, after.Y, 6);
    }

    private sealed class Resolver : IFlowRequestResolver
    {
        public Dictionary<Guid, RunItem> Items { get; } = [];

        public RunItem? Find(Guid requestId) => Items.GetValueOrDefault(requestId);

        public IReadOnlyList<RunItem> All => [.. Items.Values];
    }

    private sealed class PointComparer : IEqualityComparer<(double, double)>
    {
        public bool Equals((double, double) a, (double, double) b) => Math.Abs(a.Item1 - b.Item1) < 1e-9 && Math.Abs(a.Item2 - b.Item2) < 1e-9;

        public int GetHashCode((double, double) obj) => 0;
    }

    private sealed class FlowPointComparer : IEqualityComparer<FlowPoint>
    {
        public bool Equals(FlowPoint a, FlowPoint b) => Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9;

        public int GetHashCode(FlowPoint obj) => 0;
    }
}
