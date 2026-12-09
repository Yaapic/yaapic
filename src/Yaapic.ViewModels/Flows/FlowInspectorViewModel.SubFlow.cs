using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Domain.Flows;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

// The sub-flow part of the inspector (ADR 0037): the flow picker, the input and output mappings of a flow node, and the interface of the flow.
public sealed partial class FlowInspectorViewModel
{
    private (Guid Node, Guid? Flow) _sectionsKey;

    [ObservableProperty]
    private string _flowSearch = "";

    [ObservableProperty]
    private bool _isInputsExpanded = true;

    [ObservableProperty]
    private bool _isOutputsExpanded = true;

    [ObservableProperty]
    private string _inputsHeader = "";

    [ObservableProperty]
    private string _outputsHeader = "";

    [ObservableProperty]
    private CalledFlowChoice? _selectedFlowChoice;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenFlowCommand))]
    private bool _canOpenFlow;

    /// <summary>Raised with a flow id when the user asks to open the flow called by the selected flow node; the shell selects it in the list.</summary>
    public event EventHandler<Guid>? OpenFlowRequested;

    /// <summary>Gets the other flows of the workspace matching <see cref="FlowSearch"/>, by name.</summary>
    public ObservableCollection<CalledFlowChoice> FlowChoices { get; } = [];

    /// <summary>Gets one row per input of the called flow, then the stale rows.</summary>
    public ObservableCollection<FlowInputMappingViewModel> InputRows { get; } = [];

    /// <summary>Gets one row per output of the called flow, then the stale rows.</summary>
    public ObservableCollection<FlowOutputMappingViewModel> OutputRows { get; } = [];

    /// <summary>Gets the declared inputs of the edited flow.</summary>
    public ObservableCollection<FlowInterfaceInputViewModel> Inputs { get; } = [];

    /// <summary>Gets the declared outputs of the edited flow.</summary>
    public ObservableCollection<FlowInterfaceOutputViewModel> Outputs { get; } = [];

    [RelayCommand(CanExecute = nameof(CanOpenFlow))]
    private void OpenFlow()
    {
        if (CalledFlow(_canvas.Definition.FindNode(_nodeId)) is { } called)
        {
            OpenFlowRequested?.Invoke(this, called.Id);
        }
    }

    [RelayCommand]
    private void AddInput() =>
        Edit(d => d with { Inputs = [.. d.Inputs, new FlowInput(NextName("input", d.Inputs.Select(i => i.Name)), "")] }, null, rebuild: true);

    [RelayCommand]
    private void AddOutput() =>
        Edit(d => d with { Outputs = [.. d.Outputs, new FlowOutput(NextName("output", d.Outputs.Select(o => o.Name)))] }, null, rebuild: true);

    partial void OnFlowSearchChanged(string value) => RefreshFlowChoices();

    partial void OnSelectedFlowChoiceChanged(CalledFlowChoice? value)
    {
        if (value is not null)
        {
            EditNode(n => n with { FlowId = value.Id }, "flow", "", rebuild: true);
        }
    }

    private FlowDefinition? CalledFlow(FlowNode? node) =>
        node is { Kind: FlowNodeKind.Flow, FlowId: { } id } ? _canvas.Flows.FirstOrDefault(f => f.Id == id) : null;

    private void LoadSubFlow(FlowNode? node)
    {
        var called = CalledFlow(node);
        FlowSearch = "";
        SelectedFlowChoice = called is not null && called.Id != _canvas.Definition.Id ? new CalledFlowChoice(called.Id, called.Name) : null;
        CanOpenFlow = called is not null;
        RefreshFlowChoices();
        var inputs = new List<FlowInputMappingViewModel>();
        var outputs = new List<FlowOutputMappingViewModel>();
        if (node is { Kind: FlowNodeKind.Flow })
        {
            var declaredInputs = called?.Inputs ?? [];
            inputs.AddRange(declaredInputs.Select(i =>
                new FlowInputMappingViewModel(i.Name, i, node.Inputs.FirstOrDefault(a => a.Variable == i.Name), OnInputMappingChanged, RemoveInputMapping, FieldContext)));
            inputs.AddRange(node.Inputs.Where(a => declaredInputs.All(i => i.Name != a.Variable))
                .Select(a => new FlowInputMappingViewModel(a.Variable, null, a, OnInputMappingChanged, RemoveInputMapping, FieldContext)));
            var declaredOutputs = called?.Outputs ?? [];
            outputs.AddRange(declaredOutputs.Select(o =>
                new FlowOutputMappingViewModel(o.Name, false, node.Outputs.FirstOrDefault(m => m.Output == o.Name), OnOutputMappingChanged, RemoveOutputMapping)));
            outputs.AddRange(node.Outputs.Where(m => declaredOutputs.All(o => o.Name != m.Output))
                .Select(m => new FlowOutputMappingViewModel(m.Output, true, m, OnOutputMappingChanged, RemoveOutputMapping)));
        }

        Rebuild(InputRows, inputs);
        Rebuild(OutputRows, outputs);
        InputsHeader = Strings.FlowsInspectorInputsCount(inputs.Count);
        OutputsHeader = Strings.FlowsInspectorOutputsCount(outputs.Count);
        var key = (node?.Id ?? Guid.Empty, called?.Id);
        if (key != _sectionsKey)
        {
            _sectionsKey = key;
            IsInputsExpanded = inputs.Count <= 2 || inputs.Exists(r => r.IsStale || (r.IsRequired && !r.IsMapped));
            IsOutputsExpanded = true;
        }
    }

    private void LoadInterface(FlowDefinition flow)
    {
        Rebuild(Inputs, flow.Inputs.Select(i => new FlowInterfaceInputViewModel(i, OnInterfaceInputChanged, RemoveInterfaceInput)));
        Rebuild(Outputs, flow.Outputs.Select(o => new FlowInterfaceOutputViewModel(o, OnInterfaceOutputChanged, RemoveInterfaceOutput)));
    }

    private void RefreshFlowChoices()
    {
        var search = FlowSearch;
        var self = _canvas.Definition.Id;
        Rebuild(
            FlowChoices,
            _canvas.Flows
                .Where(f => f.Id != self && (search.Length == 0 || f.Name.Contains(search, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => new CalledFlowChoice(f.Id, f.Name)));
    }

    private void OnInputMappingChanged(FlowInputMappingViewModel row)
    {
        var name = row.InputName;
        var mapping = row.ToAssignment();
        EditNode(n => n with { Inputs = WithInput(n.Inputs, name, mapping) }, "inputs", $"/{name}");
    }

    private void RemoveInputMapping(FlowInputMappingViewModel row)
    {
        var name = row.InputName;
        EditNode(n => n with { Inputs = WithInput(n.Inputs, name, null) }, "inputs", null, rebuild: true);
    }

    private void OnOutputMappingChanged(FlowOutputMappingViewModel row)
    {
        var name = row.OutputName;
        // A target equal to the output name is the default, so it is not stored; an empty one means "not copied".
        var mapping = row.Variable == name ? null : new FlowOutputMapping(name, row.Variable);
        EditNode(n => n with { Outputs = WithOutput(n.Outputs, name, mapping) }, "outputs", $"/{name}");
    }

    private void RemoveOutputMapping(FlowOutputMappingViewModel row)
    {
        var name = row.OutputName;
        EditNode(n => n with { Outputs = WithOutput(n.Outputs, name, null) }, "outputs", null, rebuild: true);
    }

    private void OnInterfaceInputChanged(FlowInterfaceInputViewModel row, string field)
    {
        var i = Inputs.IndexOf(row);
        Edit(d => d with { Inputs = [.. d.Inputs.Select((x, j) => j == i ? row.ToInput() : x)] }, $"flow/inputs/{i}/{field}");
    }

    private void RemoveInterfaceInput(FlowInterfaceInputViewModel row)
    {
        var i = Inputs.IndexOf(row);
        Edit(d => d with { Inputs = [.. d.Inputs.Where((_, j) => j != i)] }, null, rebuild: true);
    }

    private void OnInterfaceOutputChanged(FlowInterfaceOutputViewModel row)
    {
        var i = Outputs.IndexOf(row);
        Edit(d => d with { Outputs = [.. d.Outputs.Select((x, j) => j == i ? new FlowOutput(row.Name) : x)] }, $"flow/outputs/{i}");
    }

    private void RemoveInterfaceOutput(FlowInterfaceOutputViewModel row)
    {
        var i = Outputs.IndexOf(row);
        Edit(d => d with { Outputs = [.. d.Outputs.Where((_, j) => j != i)] }, null, rebuild: true);
    }

    // Replaces the row of an input, adds it, or removes it when the mapping is null.
    private static IReadOnlyList<FlowAssignment> WithInput(IReadOnlyList<FlowAssignment> rows, string name, FlowAssignment? mapping)
    {
        if (mapping is null)
        {
            return [.. rows.Where(a => a.Variable != name)];
        }

        var at = rows.ToList().FindIndex(a => a.Variable == name);
        return at < 0 ? [.. rows, mapping] : [.. rows.Select((a, j) => j == at ? mapping : a)];
    }

    private static IReadOnlyList<FlowOutputMapping> WithOutput(IReadOnlyList<FlowOutputMapping> rows, string name, FlowOutputMapping? mapping)
    {
        if (mapping is null)
        {
            return [.. rows.Where(m => m.Output != name)];
        }

        var at = rows.ToList().FindIndex(m => m.Output == name);
        return at < 0 ? [.. rows, mapping] : [.. rows.Select((m, j) => j == at ? mapping : m)];
    }

    private static string NextName(string stem, IEnumerable<string> taken)
    {
        var used = taken.ToHashSet(StringComparer.Ordinal);
        var name = stem;
        for (var n = 2; used.Contains(name); n++)
        {
            name = stem + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return name;
    }
}
