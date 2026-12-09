using Yaapic.Core.Flows;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Core.Runner;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

// F-02, F-03, F-06 and F-12 of the flows UX audit.
public sealed class FlowUxAuditTests
{
    private static readonly FlowNode Start = new(Guid.NewGuid(), FlowNodeKind.Start, "Start", 40, 120);
    private static readonly FlowNode Code = new(Guid.NewGuid(), FlowNodeKind.Script, "Code", 300, 120) { Script = ScriptBlock.Empty };
    private static readonly FlowNode Lost = new(Guid.NewGuid(), FlowNodeKind.End, "Lost", 600, 400);

    private readonly FlowCanvasViewModel _canvas = new(new TreeFlowRequestResolver([]));

    private static FlowEdge Edge(FlowNode from, string port, FlowNode to) => new(Guid.NewGuid(), from.Id, port, to.Id);

    private FlowDefinition Load(params FlowNode[] nodes)
    {
        var flow = new FlowDefinition(Guid.NewGuid(), "f", [], nodes, []);
        _canvas.Load(flow);
        return flow;
    }

    [Fact]
    public void Nodes_carry_their_validation_issues()
    {
        Load(Start, Code, Lost);

        var code = _canvas.Nodes.Single(n => n.Id == Code.Id);
        var lost = _canvas.Nodes.Single(n => n.Id == Lost.Id);
        Assert.True(code.HasError);
        Assert.Contains(Strings.FlowsIssueScriptEmpty("Code"), code.IssueText);
        Assert.False(lost.HasError);
        Assert.True(lost.HasWarning);
        Assert.Equal(Strings.FlowsIssueUnreachable("Lost"), lost.IssueText);
        Assert.False(_canvas.Nodes.Single(n => n.Id == Start.Id).HasError);
        Assert.Equal(code.IssueText, code.ToolTipText);
    }

    [Fact]
    public void A_fixed_node_loses_its_marker()
    {
        Load(Start, Code);
        _canvas.Apply(_canvas.Definition with
        {
            Nodes = [.. _canvas.Definition.Nodes.Select(n => n.Id == Code.Id ? n with { Script = new ScriptBlock(ScriptLanguage.JavaScript, "1") } : n)],
        });

        Assert.False(_canvas.Nodes.Single(n => n.Id == Code.Id).HasError);
    }

    [Fact]
    public void The_inspector_lists_the_issues_of_the_selected_node_and_follows_edits()
    {
        Load(Start, Code);
        var inspector = new FlowInspectorViewModel(_canvas);

        _canvas.Select(Code.Id);
        Assert.Contains(inspector.NodeIssues, r => r.Severity == FlowIssueSeverity.Error && r.NodeId == Code.Id);

        inspector.ScriptSource = "1";
        Assert.DoesNotContain(inspector.NodeIssues, r => r.Severity == FlowIssueSeverity.Error);

        _canvas.Select(Start.Id);
        Assert.Empty(inspector.NodeIssues);
    }

    [Fact]
    public void The_issue_pill_counts_errors_and_warnings_and_explains_a_blocked_run()
    {
        Load(Start, Code, Lost);
        var issues = new FlowIssuesViewModel(_canvas);

        Assert.True(issues.HasIssues);
        Assert.Equal($"{Strings.FlowsIssuesErrorsOne(1)}, {Strings.FlowsIssuesWarningsOther(3)}", issues.SummaryText);
        Assert.Equal(Strings.FlowsRunBlocked(Strings.FlowsIssuesErrorsOne(1)), issues.RunBlockedText);
        Assert.Contains(issues.SummaryText, issues.ButtonName);

        Load(Start);
        Assert.False(issues.HasIssues);
        Assert.Equal("", issues.SummaryText);
        Assert.Equal("", issues.RunBlockedText);
    }

    [Fact]
    public void Add_node_goes_to_the_right_of_the_selected_node_and_connects_in_one_undo_step()
    {
        var flow = Load(Start);
        _canvas.Select(Start.Id);

        _canvas.AddNodeCommand.Execute(FlowNodeKind.Delay);

        var added = _canvas.Definition.Nodes.Single(n => n.Kind == FlowNodeKind.Delay);
        Assert.True(added.X >= Start.X + FlowGeometry.NodeWidth);
        Assert.Equal(Start.Y, added.Y);
        var edge = Assert.Single(_canvas.Definition.Edges);
        Assert.Equal((Start.Id, FlowPorts.Out, added.Id), (edge.From, edge.Port, edge.To));
        Assert.Equal(added.Id, _canvas.SelectedNode?.Id);

        _canvas.UndoCommand.Execute(null);
        Assert.Same(flow, _canvas.Definition);
    }

    [Fact]
    public void Add_node_leaves_a_taken_port_alone_and_a_chain_grows_rightwards()
    {
        var flow = Load(Start, Lost) with { Edges = [Edge(Start, FlowPorts.Out, Lost)] };
        _canvas.Load(flow);
        _canvas.Select(Start.Id);

        _canvas.AddNodeCommand.Execute(FlowNodeKind.Delay);
        Assert.Single(_canvas.Definition.Edges);

        _canvas.AddNodeCommand.Execute(FlowNodeKind.Delay); // the first added node is selected now
        var delays = _canvas.Definition.Nodes.Where(n => n.Kind == FlowNodeKind.Delay).ToList();
        Assert.True(delays[1].X > delays[0].X);
        Assert.Contains(_canvas.Definition.Edges, e => e.From == delays[0].Id && e.To == delays[1].Id);
    }

    [Fact]
    public void A_node_with_no_output_port_still_gets_the_new_node_beside_it_unconnected()
    {
        Load(Start, Lost);
        _canvas.Select(Lost.Id);

        _canvas.AddNodeCommand.Execute(FlowNodeKind.Delay);

        Assert.Empty(_canvas.Definition.Edges);
        Assert.True(_canvas.Definition.Nodes.Single(n => n.Kind == FlowNodeKind.Delay).X > Lost.X);
    }

    [Fact]
    public void A_finished_step_gives_its_node_a_tooltip_with_outcome_port_and_first_error_line()
    {
        Load(Start);
        var step = new FlowStepResult(0, Start.Id, "Start", FlowNodeKind.Start, FlowStepOutcome.Failed, FlowPorts.Out, TimeSpan.FromMilliseconds(12), null, [], [], "boom\nsecond line");

        _canvas.MarkStep(step);

        var text = _canvas.Nodes.Single().ToolTipText;
        Assert.StartsWith(Strings.RunnerOutcomeFailed, text);
        Assert.Contains(FlowTexts.PortLabel(FlowPorts.Out), text);
        Assert.EndsWith("\nboom", text);

        _canvas.ResetRunState();
        Assert.Equal("", _canvas.Nodes.Single().ToolTipText);
    }
}
