using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowInspectorViewModelTests
{
    private static readonly FlowNode Start = new(Guid.NewGuid(), FlowNodeKind.Start, "Start", 40, 120);
    private static readonly FlowNode Login = new(Guid.NewGuid(), FlowNodeKind.Request, "Login", 300, 120);
    private static readonly FlowNode Cond = new(Guid.NewGuid(), FlowNodeKind.Condition, "Check", 600, 120);
    private static readonly FlowNode Loop = new(Guid.NewGuid(), FlowNodeKind.ForEach, "Loop", 900, 120)
    {
        ForEach = new FlowForEach(FlowValueSources.Body, "$.items"),
    };

    private static readonly FlowNode Wait = new(Guid.NewGuid(), FlowNodeKind.Delay, "Wait", 1200, 120) { DelayMs = 500 };
    private static readonly FlowNode Script = new(Guid.NewGuid(), FlowNodeKind.Script, "Code", 1500, 120) { Script = ScriptBlock.Empty };
    private static readonly FlowNode Vars = new(Guid.NewGuid(), FlowNodeKind.SetVariable, "Vars", 1800, 120);
    private static readonly FlowNode Gate = new(Guid.NewGuid(), FlowNodeKind.Assert, "Gate", 2100, 120);

    private readonly Resolver _requests = new();
    private readonly FlowCanvasViewModel _canvas;
    private readonly FlowInspectorViewModel _vm;

    public FlowInspectorViewModelTests()
    {
        _canvas = new FlowCanvasViewModel(_requests);
        _canvas.Load(new FlowDefinition(Guid.NewGuid(), "Checkout", [new KeyValueEntry("a", "1")], [Start, Login, Cond, Loop, Wait, Script, Vars, Gate], []));
        _vm = new FlowInspectorViewModel(_canvas);
    }

    private FlowNode Def(FlowNode n) => _canvas.Definition.FindNode(n.Id)!;

    private void Select(FlowNode n)
    {
        _canvas.Select(n.Id);
    }

    [Fact]
    public void Mode_follows_the_selection()
    {
        Assert.Equal(FlowInspectorMode.Flow, _vm.Mode);
        Assert.Equal("Checkout", _vm.FlowName);
        Select(Login);
        Assert.Equal(FlowInspectorMode.Node, _vm.Mode);
        Assert.Equal("Login", _vm.NodeName);
        Assert.Equal(FlowTexts.KindName(FlowNodeKind.Request), _vm.KindText);
        Assert.True(_vm.CanDelete);
        Select(Start);
        Assert.False(_vm.CanDelete);
    }

    [Fact]
    public void Selecting_an_edge_shows_its_name_and_a_delete()
    {
        _canvas.SetLink(Start.Id, FlowPorts.Out, Login.Id);
        var mid = _canvas.Edges[0].Curve.At(0.5);
        _canvas.PointerPressed(mid.X, mid.Y, FlowPointerButton.Left, FlowModifiers.None);
        _canvas.PointerReleased(mid.X, mid.Y);
        Assert.Equal(FlowInspectorMode.Edge, _vm.Mode);
        Assert.Equal(_canvas.Edges[0].AccessibleName, _vm.EdgeText);
        Assert.True(_vm.CanDelete);
        _vm.DeleteCommand.Execute(null);
        Assert.Empty(_canvas.Definition.Edges);
        Assert.Equal(FlowInspectorMode.Flow, _vm.Mode);
    }

    [Fact]
    public void Editing_the_flow_name_and_variables_updates_the_definition()
    {
        _vm.FlowName = "Pay";
        Assert.Equal("Pay", _canvas.Definition.Name);
        _vm.Variables[0].Value = "2";
        Assert.Equal("2", _canvas.Definition.Variables[0].Value);
        _vm.AddVariableCommand.Execute(null);
        Assert.Equal(2, _vm.Variables.Count);
        _vm.Variables[1].Key = "b";
        Assert.Equal("b", _canvas.Definition.Variables[1].Key);
        _vm.Variables[0].RemoveCommand.Execute(null);
        Assert.Equal(["b"], _canvas.Definition.Variables.Select(v => v.Key));
    }

    [Fact]
    public void Typing_three_characters_is_one_undo_step()
    {
        Select(Login);
        _vm.NodeName = "L";
        _vm.NodeName = "Lo";
        _vm.NodeName = "Log";
        Assert.Equal("Log", Def(Login).Name);
        _canvas.UndoCommand.Execute(null);
        Assert.Equal("Login", Def(Login).Name);
        Assert.Equal("Login", _vm.NodeName);
    }

    [Fact]
    public void Script_settings_update_the_node()
    {
        Select(Script);
        _vm.ScriptLanguage = ScriptLanguage.Lua;
        _vm.ScriptSource = "x = 1";
        Assert.Equal(new ScriptBlock(ScriptLanguage.Lua, "x = 1"), Def(Script).Script);
    }

    [Fact]
    public void For_each_settings_update_the_node_and_reject_an_out_of_range_bound()
    {
        Select(Loop);
        _vm.ForEachSource = FlowValueSources.Variable;
        _vm.ForEachName = "ids";
        _vm.ItemVariable = "id";
        _vm.MaxItems = 20;
        Assert.Equal(new FlowForEach(FlowValueSources.Variable, "ids", "id", 20), Def(Loop).ForEach);
        _vm.MaxItems = 0;
        Assert.Equal(20, Def(Loop).ForEach!.MaxItems);
        Assert.Equal(Strings.FlowsMaxItemsRange, _vm.MaxItemsError);
        _vm.MaxItems = 10_001;
        Assert.Equal(20, Def(Loop).ForEach!.MaxItems);
        _vm.MaxItems = 30;
        Assert.Equal("", _vm.MaxItemsError);
        Assert.Equal(30, Def(Loop).ForEach!.MaxItems);
    }

    [Fact]
    public void Delay_is_applied_in_range_only()
    {
        Select(Wait);
        _vm.DelayMs = 250;
        Assert.Equal(250, Def(Wait).DelayMs);
        _vm.DelayMs = 60_001;
        Assert.Equal(250, Def(Wait).DelayMs);
        Assert.Equal(Strings.FlowsDelayRange, _vm.DelayError);
        _vm.DelayMs = 0;
        Assert.Equal(0, Def(Wait).DelayMs);
    }

    [Fact]
    public void Request_search_filters_and_selecting_a_choice_sets_the_request()
    {
        var a = HttpRequestDefinition.Create("Get users");
        var b = HttpRequestDefinition.Create("Post order");
        _requests.Items[a.Id] = new RunItem(a, "Shop/Users");
        _requests.Items[b.Id] = new RunItem(b, "Shop");
        _canvas.SetRequests(_requests);
        Select(Login);
        Assert.Equal(2, _vm.RequestChoices.Count);
        _vm.RequestSearch = "users";
        var choice = Assert.Single(_vm.RequestChoices);
        Assert.Equal("Shop/Users/Get users", choice.Path);
        _vm.SelectedRequest = choice;
        Assert.Equal(a.Id, Def(Login).RequestId);

        Guid? opened = null;
        _vm.OpenRequestRequested += (_, id) => opened = id;
        _vm.OpenRequestCommand.Execute(null);
        Assert.Equal(a.Id, opened);
    }

    [Fact]
    public void Check_rows_edit_the_node_and_enable_or_disable_name_and_value()
    {
        Select(Cond);
        _vm.AddCheckCommand.Execute(null);
        var row = Assert.Single(_vm.Checks);
        Assert.Equal(new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, "200"), Def(Cond).Checks[0]);
        Assert.False(row.IsNameEnabled);
        Assert.True(row.IsValueEnabled);
        row.Source = FlowValueSources.Header;
        row.Operator = FlowOperators.Exists;
        Assert.True(row.IsNameEnabled);
        Assert.False(row.IsValueEnabled);
        Assert.Equal(FlowOperators.Exists, Def(Cond).Checks[0].Operator);
        _vm.Match = FlowMatch.Any;
        Assert.Equal(FlowMatch.Any, Def(Cond).Match);
        row.RemoveCommand.Execute(null);
        Assert.Empty(Def(Cond).Checks);
    }

    [Fact]
    public void Assert_checks_carry_a_label_and_assignments_edit_the_node()
    {
        Select(Gate);
        Assert.True(_vm.ShowCheckLabel);
        _vm.AddCheckCommand.Execute(null);
        _vm.Checks[0].Label = "ok";
        Assert.Equal("ok", Def(Gate).Checks[0].Label);

        Select(Vars);
        _vm.AddAssignmentCommand.Execute(null);
        _vm.Assignments[0].Variable = "token";
        Assert.Equal("token", Def(Vars).Assignments[0].Variable);
        _vm.Assignments[0].RemoveCommand.Execute(null);
        Assert.Empty(Def(Vars).Assignments);
    }

    [Fact]
    public void Links_show_the_target_and_selecting_one_sets_the_link()
    {
        Select(Login);
        Assert.Equal([FlowPorts.Out, FlowPorts.Error], _vm.Links.Select(l => l.Port));
        var link = _vm.Links[0];
        Assert.Equal(Strings.FlowsInspectorNoLink, link.Choices[0].Title);
        Assert.Contains(link.Choices, c => c.Id == Login.Id);
        Assert.DoesNotContain(link.Choices, c => c.Id == Start.Id);
        Assert.Null(link.SelectedTarget.Id);

        link.SelectedTarget = link.Choices.Single(c => c.Id == Cond.Id);
        var edge = Assert.Single(_canvas.Definition.Edges);
        Assert.Equal((Login.Id, FlowPorts.Out, Cond.Id), (edge.From, edge.Port, edge.To));
        Assert.Equal(Cond.Id, _vm.Links[0].SelectedTarget.Id);
        Assert.False(_vm.Links[0].HasSeveral);
    }

    [Fact]
    public void A_port_with_several_edges_says_so()
    {
        _canvas.Apply(_canvas.Definition with
        {
            Edges = [new(Guid.NewGuid(), Login.Id, FlowPorts.Out, Cond.Id), new(Guid.NewGuid(), Login.Id, FlowPorts.Out, Loop.Id)],
        });
        Select(Login);
        Assert.True(_vm.Links[0].HasSeveral);
        Assert.Equal(Strings.FlowsSeveralLinks(2), _vm.Links[0].SeveralText);
    }

    [Fact]
    public void A_read_only_canvas_refuses_edits()
    {
        Select(Login);
        _canvas.IsReadOnly = true;
        Assert.False(_vm.CanDelete);
        _vm.NodeName = "Other";
        Assert.Equal("Login", Def(Login).Name);
        Assert.Equal("Login", _vm.NodeName);
        _vm.FlowName = "Other";
        Assert.Equal("Checkout", _canvas.Definition.Name);
    }

    [Fact]
    public void Issues_list_an_error_and_a_missing_request_and_select_the_node()
    {
        var gone = Guid.NewGuid();
        _canvas.Apply(_canvas.Definition with
        {
            Nodes = [.. _canvas.Definition.Nodes.Where(n => n.Id != Start.Id).Select(n => n.Id == Login.Id ? n with { RequestId = gone } : n)],
        });
        var issues = new FlowIssuesViewModel(_canvas);
        Assert.True(issues.HasErrors);
        Assert.Contains(issues.Issues, i => i.Severity == FlowIssueSeverity.Error && i.Text == Strings.FlowsIssueNoStart);
        var missing = Assert.Single(issues.Issues, i => i.Text == Strings.FlowsIssueRequestNotFound("Login"));
        Assert.Equal(FlowIssueSeverity.Warning, missing.Severity);
        issues.SelectIssueCommand.Execute(missing);
        Assert.Equal(Login.Id, _canvas.SelectedNode?.Id);
    }

    private sealed class Resolver : IFlowRequestResolver
    {
        public Dictionary<Guid, RunItem> Items { get; } = [];

        public RunItem? Find(Guid requestId) => Items.GetValueOrDefault(requestId);

        public IReadOnlyList<RunItem> All => [.. Items.Values];
    }
}
