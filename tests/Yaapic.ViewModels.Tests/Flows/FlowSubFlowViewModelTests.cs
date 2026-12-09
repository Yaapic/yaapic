using Yaapic.Core.Flows;
using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowSubFlowViewModelTests
{
    private static readonly FlowNode Start = new(Guid.NewGuid(), FlowNodeKind.Start, "Start", 40, 120);

    private readonly FlowDefinition _login = new(Guid.NewGuid(), "Login", [], [], [])
    {
        Inputs = [new FlowInput("user", "alice"), new FlowInput("password", null)],
        Outputs = [new FlowOutput("token")],
    };

    private readonly FlowDefinition _other = new(Guid.NewGuid(), "Other", [], [], []);
    private readonly FlowNode _call;
    private readonly FlowDefinition _main;
    private readonly FlowCanvasViewModel _canvas;
    private readonly FlowInspectorViewModel _vm;

    public FlowSubFlowViewModelTests()
    {
        _call = new FlowNode(Guid.NewGuid(), FlowNodeKind.Flow, "Log in", 300, 120) { FlowId = _login.Id };
        _main = new FlowDefinition(Guid.NewGuid(), "Main", [], [Start, _call], []);
        _canvas = new FlowCanvasViewModel(new TreeFlowRequestResolver([]));
        _canvas.Load(_main);
        _canvas.SetFlows([_main, _login, _other]);
        _vm = new FlowInspectorViewModel(_canvas);
        _canvas.Select(_call.Id);
    }

    private FlowNode Call => _canvas.Definition.FindNode(_call.Id)!;

    [Fact]
    public void Adding_a_sub_flow_node_selects_it()
    {
        _canvas.AddNodeCommand.Execute(FlowNodeKind.Flow);
        var node = _canvas.Definition.Nodes[^1];
        Assert.Equal(FlowNodeKind.Flow, node.Kind);
        Assert.Equal(Strings.FlowsKindFlow, node.Name);
        Assert.Equal(node.Id, _canvas.SelectedNode?.Id);
        Assert.Equal("", _canvas.SelectedNode!.Summary);
        Assert.DoesNotContain(Strings.FlowsIssueFlowNotFound(node.Name), _canvas.SelectedNode.IssueText);
    }

    [Fact]
    public void Summary_is_the_called_flow_name_or_a_missing_flow_warning()
    {
        var vm = _canvas.Nodes.Single(n => n.Id == _call.Id);
        Assert.Equal("Login", vm.Summary);
        Assert.DoesNotContain(Strings.FlowsIssueFlowNotFound(vm.Title), vm.IssueText);
        _canvas.SetFlows([_main, _other]);
        Assert.Equal(Strings.FlowsMissingFlow, vm.Summary);
        Assert.True(vm.HasWarning);
        Assert.Contains(Strings.FlowsIssueFlowNotFound(vm.Title), vm.IssueText);
    }

    [Fact]
    public void The_picker_excludes_the_edited_flow_filters_and_selects()
    {
        Assert.Equal(["Login", "Other"], _vm.FlowChoices.Select(c => c.Name));
        Assert.Equal("Login", _vm.SelectedFlowChoice?.Name);
        _vm.FlowSearch = "OTH";
        Assert.Equal(["Other"], _vm.FlowChoices.Select(c => c.Name));
        _vm.SelectedFlowChoice = _vm.FlowChoices[0];
        Assert.Equal(_other.Id, Call.FlowId);
        Assert.Equal("Other", _canvas.Nodes.Single(n => n.Id == _call.Id).Summary);
    }

    [Fact]
    public void Open_flow_raises_its_event_and_is_disabled_for_a_missing_flow()
    {
        Guid? opened = null;
        _vm.OpenFlowRequested += (_, id) => opened = id;
        Assert.True(_vm.OpenFlowCommand.CanExecute(null));
        _vm.OpenFlowCommand.Execute(null);
        Assert.Equal(_login.Id, opened);
        _canvas.SetFlows([_main, _other]);
        Assert.False(_vm.OpenFlowCommand.CanExecute(null));
    }

    [Fact]
    public void Input_rows_follow_the_called_interface_and_map_or_clear_a_source()
    {
        Assert.Equal(["user", "password"], _vm.InputRows.Select(r => r.InputName));
        Assert.Equal("alice", _vm.InputRows[0].Placeholder);
        Assert.False(_vm.InputRows[0].IsRequired);
        Assert.Equal(Strings.FlowsInspectorRequired, _vm.InputRows[1].Placeholder);
        Assert.True(_vm.InputRows[1].IsRequired);
        Assert.False(_vm.InputRows[1].IsMapped);

        _vm.InputRows[1].Source = FlowValueSources.Variable;
        _vm.InputRows[1].Name = "secret";
        Assert.Equal([new FlowAssignment("password", FlowValueSources.Variable, "secret")], Call.Inputs);
        Assert.True(_vm.InputRows[1].IsMapped);

        _vm.InputRows[1].Source = null;
        Assert.Empty(Call.Inputs);
    }

    [Fact]
    public void An_unmapped_input_lists_its_default_or_not_mapped_first_and_choosing_it_unmaps()
    {
        Assert.Equal(Strings.FlowsInspectorUseDefault("alice"), _vm.InputRows[0].SourceChoices[0].Text);
        Assert.Equal(FlowInputMappingViewModel.UnmappedValue, _vm.InputRows[0].SourceChoices[0].Value);
        Assert.Equal(Strings.FlowsInspectorNotMapped, _vm.InputRows[1].SourceChoices[0].Text);
        Assert.False(_vm.InputRows[0].IsValueEnabled);

        _vm.InputRows[0].Source = FlowValueSources.Text;
        _vm.InputRows[0].Name = "bob";
        Assert.True(_vm.InputRows[0].IsValueEnabled);
        _vm.InputRows[0].Source = FlowInputMappingViewModel.UnmappedValue;
        Assert.Null(_vm.InputRows[0].Source);
        Assert.Equal("", _vm.InputRows[0].Name);
        Assert.False(_vm.InputRows[0].IsValueEnabled);
        Assert.Empty(Call.Inputs);
    }

    [Fact]
    public void Mapping_sections_expand_by_the_rules_and_show_counts()
    {
        Assert.Equal(Strings.FlowsInspectorInputsCount(2), _vm.InputsHeader);
        Assert.Equal(Strings.FlowsInspectorOutputsCount(1), _vm.OutputsHeader);
        Assert.True(_vm.IsInputsExpanded);
        Assert.True(_vm.IsOutputsExpanded);

        var three = _login with { Inputs = [new FlowInput("a", ""), new FlowInput("b", ""), new FlowInput("c", "")] };
        _canvas.SetFlows([_main, three, _other]);
        _canvas.Select(Start.Id);
        _canvas.Select(_call.Id);
        Assert.False(_vm.IsInputsExpanded);
        Assert.True(_vm.IsOutputsExpanded);

        var required = _login with { Inputs = [new FlowInput("a", ""), new FlowInput("b", ""), new FlowInput("c", null)] };
        _canvas.SetFlows([_main, required, _other]);
        _canvas.Select(Start.Id);
        _canvas.Select(_call.Id);
        Assert.True(_vm.IsInputsExpanded);
    }

    [Fact]
    public void A_stale_input_row_shows_and_removes()
    {
        _canvas.Apply(_canvas.Definition with
        {
            Nodes = [Start, Call with { Inputs = [new FlowAssignment("gone", FlowValueSources.Text, "x")] }],
        });
        Assert.Equal(["user", "password", "gone"], _vm.InputRows.Select(r => r.InputName));
        var stale = _vm.InputRows[2];
        Assert.True(stale.IsStale);
        Assert.Equal(Strings.FlowsInspectorStaleInput, stale.StaleText);
        stale.RemoveCommand.Execute(null);
        Assert.Empty(Call.Inputs);
        Assert.Equal(2, _vm.InputRows.Count);
    }

    [Fact]
    public void Output_rows_store_only_renamed_or_emptied_targets()
    {
        var row = Assert.Single(_vm.OutputRows);
        Assert.Equal("token", row.OutputName);
        Assert.Equal("token", row.Variable);
        Assert.Empty(Call.Outputs);

        row.Variable = "authToken";
        Assert.Equal([new FlowOutputMapping("token", "authToken")], Call.Outputs);
        row.Variable = "";
        Assert.Equal([new FlowOutputMapping("token", "")], Call.Outputs);
        row.Variable = "token";
        Assert.Empty(Call.Outputs);
    }

    [Fact]
    public void A_stale_output_row_shows_and_removes()
    {
        _canvas.Apply(_canvas.Definition with
        {
            Nodes = [Start, Call with { Outputs = [new FlowOutputMapping("gone", "x")] }],
        });
        Assert.Equal(["token", "gone"], _vm.OutputRows.Select(r => r.OutputName));
        Assert.Equal(Strings.FlowsInspectorStaleOutput, _vm.OutputRows[1].StaleText);
        _vm.OutputRows[1].RemoveCommand.Execute(null);
        Assert.Empty(Call.Outputs);
    }

    [Fact]
    public void Edits_of_one_input_row_are_one_undo_step()
    {
        _vm.InputRows[0].Source = FlowValueSources.Text;
        _vm.InputRows[0].Name = "b";
        _vm.InputRows[0].Name = "bo";
        _vm.InputRows[0].Name = "bob";
        Assert.Equal([new FlowAssignment("user", FlowValueSources.Text, "bob")], Call.Inputs);
        _canvas.UndoCommand.Execute(null);
        Assert.Empty(Call.Inputs);
    }

    [Fact]
    public void The_flow_interface_is_edited_with_one_undo_step_per_field()
    {
        _canvas.Load(_main);
        Assert.Equal(FlowInspectorMode.Flow, _vm.Mode);
        _vm.AddInputCommand.Execute(null);
        _vm.AddInputCommand.Execute(null);
        _vm.AddOutputCommand.Execute(null);
        Assert.Equal(["input", "input2"], _canvas.Definition.Inputs.Select(i => i.Name));
        Assert.Equal(["output"], _canvas.Definition.Outputs.Select(o => o.Name));

        _vm.Inputs[0].Name = "u";
        _vm.Inputs[0].Name = "us";
        _vm.Inputs[0].Default = "x";
        Assert.Equal(new FlowInput("us", "x"), _canvas.Definition.Inputs[0]);
        _canvas.UndoCommand.Execute(null);
        Assert.Equal(new FlowInput("us", ""), _canvas.Definition.Inputs[0]);
        _canvas.UndoCommand.Execute(null);
        Assert.Equal(new FlowInput("input", ""), _canvas.Definition.Inputs[0]);

        _vm.Inputs[0].IsRequired = true;
        Assert.Null(_canvas.Definition.Inputs[0].Default);
        _vm.Inputs[0].IsRequired = false;
        Assert.Equal("", _canvas.Definition.Inputs[0].Default);

        _vm.Outputs[0].Name = "result";
        Assert.Equal("result", _canvas.Definition.Outputs[0].Name);
        _vm.Outputs[0].RemoveCommand.Execute(null);
        _vm.Inputs[1].RemoveCommand.Execute(null);
        Assert.Empty(_canvas.Definition.Outputs);
        Assert.Equal(["input"], _canvas.Definition.Inputs.Select(i => i.Name));
    }

    [Fact]
    public void Issues_list_a_missing_flow_and_a_cycle_and_select_the_node()
    {
        var back = new FlowDefinition(_login.Id, "Login", [], [new FlowNode(Guid.NewGuid(), FlowNodeKind.Flow, "Back", 0, 0) { FlowId = _main.Id }], [])
        {
            Inputs = _login.Inputs,
            Outputs = _login.Outputs,
        };
        _canvas.SetFlows([_main, back, _other]);
        var issues = new FlowIssuesViewModel(_canvas);
        var cycle = Assert.Single(issues.Issues, i => i.Text == Strings.FlowsIssueSubFlowCycle("Log in"));
        Assert.Equal(FlowIssueSeverity.Error, cycle.Severity);
        Assert.True(issues.HasErrors);
        issues.SelectIssueCommand.Execute(cycle);
        Assert.Equal(_call.Id, _canvas.SelectedNode?.Id);

        _canvas.SetFlows([_main, _other]);
        Assert.Contains(issues.Issues, i => i.Text == Strings.FlowsIssueFlowNotFound("Log in"));
    }

    [Fact]
    public void A_read_only_canvas_refuses_the_sub_flow_edits()
    {
        _canvas.IsReadOnly = true;
        _vm.SelectedFlowChoice = _vm.FlowChoices.Single(c => c.Name == "Other");
        _vm.InputRows[0].Source = FlowValueSources.Text;
        _vm.OutputRows[0].Variable = "x";
        _vm.AddInputCommand.Execute(null);
        Assert.Equal(_login.Id, Call.FlowId);
        Assert.Empty(Call.Inputs);
        Assert.Empty(Call.Outputs);
        Assert.Empty(_canvas.Definition.Inputs);
        Assert.Equal("Login", _vm.SelectedFlowChoice?.Name);
        Assert.False(_vm.InputRows[0].IsMapped);
        Assert.Equal("token", _vm.OutputRows[0].Variable);
    }
}
