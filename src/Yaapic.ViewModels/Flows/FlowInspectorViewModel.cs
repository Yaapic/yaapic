using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Scripting;

namespace Yaapic.ViewModels.Flows;

/// <summary>The right-hand inspector of the Flows view: the flow, the selected node or the selected edge (ADR 0031).</summary>
/// <remarks>Every edit builds a new <see cref="FlowDefinition"/> and applies it through the canvas, so it is undoable and refused while the canvas is read-only.</remarks>
public sealed partial class FlowInspectorViewModel : ObservableObject
{
    private readonly FlowCanvasViewModel _canvas;
    private readonly IVariableScopeProvider? _scopes;
    private readonly Func<Guid, IReadOnlyList<FlowVariableValue>>? _lastRun;
    private readonly Func<string, Task>? _copy;
    private bool _loading;
    private bool _applying;
    private Guid _nodeId;

    [ObservableProperty]
    private FlowInspectorMode _mode;

    [ObservableProperty]
    private string _edgeText = "";

    [ObservableProperty]
    private string _flowName = "";

    [ObservableProperty]
    private string _nodeName = "";

    [ObservableProperty]
    private string _kindText = "";

    [ObservableProperty]
    private FlowNodeKind? _nodeKind;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private bool _canDelete;

    [ObservableProperty]
    private string _requestSearch = "";

    [ObservableProperty]
    private FlowRequestChoice? _selectedRequest;

    [ObservableProperty]
    private ScriptLanguage _scriptLanguage;

    [ObservableProperty]
    private string _scriptSource = "";

    [ObservableProperty]
    private FlowMatch _match;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ForEachNameHint))]
    [NotifyPropertyChangedFor(nameof(ForEachNameContext))]
    private string _forEachSource = FlowValueSources.Body;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ForEachNameContext))]
    private VariableContext? _fieldContext;

    [ObservableProperty]
    private string _forEachName = "";

    [ObservableProperty]
    private string _itemVariable = "";

    [ObservableProperty]
    private int _maxItems;

    [ObservableProperty]
    private string _maxItemsError = "";

    [ObservableProperty]
    private int _delayMs;

    [ObservableProperty]
    private string _delayError = "";

    /// <summary>Initializes a new instance of the <see cref="FlowInspectorViewModel"/> class.</summary>
    /// <param name="canvas">The canvas the inspector edits.</param>
    /// <param name="scopes">The variable scopes the <c>{{variables}}</c> of the node fields resolve against; <see langword="null"/> keeps the fields plain.</param>
    /// <param name="lastRun">Gives the final variables of the last run of a flow, offered as suggestions; <see langword="null"/> offers none.</param>
    /// <param name="copy">Puts a text on the clipboard, for the "copy reference" buttons; <see langword="null"/> makes them do nothing.</param>
    public FlowInspectorViewModel(
        FlowCanvasViewModel canvas, IVariableScopeProvider? scopes = null, Func<Guid, IReadOnlyList<FlowVariableValue>>? lastRun = null, Func<string, Task>? copy = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        _canvas = canvas;
        _scopes = scopes;
        _lastRun = lastRun;
        _copy = copy;
        canvas.SelectionChanged += (_, _) => Refresh();
        canvas.DefinitionChanged += (_, _) =>
        {
            if (_applying)
            {
                RefreshLinks();
                RefreshIssues();
            }
            else
            {
                Refresh();
            }
        };
        canvas.RequestsChanged += (_, _) => Refresh();
        canvas.FlowsChanged += (_, _) => Refresh();
        canvas.PropertyChanged += OnCanvasPropertyChanged;
        Refresh();
    }

    /// <summary>Raised with a request id when the user asks to open the request of the selected request node; the shell opens it in a tab.</summary>
    public event EventHandler<Guid>? OpenRequestRequested;

    /// <summary>Gets the languages of the script editor.</summary>
    public static IReadOnlyList<ScriptLanguageChoice> Languages => ScriptBlockEditorViewModel.Languages;

    /// <summary>Gets the match modes of a condition node.</summary>
    public static IReadOnlyList<FlowMatchChoice> Matches { get; } =
    [
        new(FlowMatch.All, Strings.FlowsMatchAll),
        new(FlowMatch.Any, Strings.FlowsMatchAny),
    ];

    /// <summary>Gets the sources a for-each node can read.</summary>
    public static IReadOnlyList<FlowChoice> Sources => FlowCheckViewModel.Sources;

    /// <summary>Gets the initial variables of the flow.</summary>
    public ObservableCollection<FlowVariableRowViewModel> Variables { get; } = [];

    /// <summary>Gets the requests matching <see cref="RequestSearch"/>.</summary>
    public ObservableCollection<FlowRequestChoice> RequestChoices { get; } = [];

    /// <summary>Gets the checks of a condition or assert node.</summary>
    public ObservableCollection<FlowCheckViewModel> Checks { get; } = [];

    /// <summary>Gets the assignments of a set-variable node.</summary>
    public ObservableCollection<FlowAssignmentViewModel> Assignments { get; } = [];

    /// <summary>Gets the validation issues of the selected node, shown at the top of the node form.</summary>
    public ObservableCollection<FlowIssueRow> NodeIssues { get; } = [];

    /// <summary>Gets one "Next node" picker per output port of the selected node.</summary>
    public ObservableCollection<FlowPortLinkViewModel> Links { get; } = [];

    /// <summary>Gets the context of the for-each name box: the text source reads it as a template, the variable source as a name that may be typed as <c>{{name}}</c>.</summary>
    public VariableContext? ForEachNameContext => FlowTexts.NameTakesVariables(ForEachSource) ? FieldContext : null;

    /// <summary>Gets the hint of the for-each name box for the current source.</summary>
    public string ForEachNameHint => FlowTexts.NameHint(ForEachSource);

    /// <summary>Gets the explanation above the assignments of a set-variable node: how later blocks, requests and scripts reuse the values.</summary>
    public static string SetVariableHint => Strings.FlowsSetVariableHint;

    /// <summary>Gets the tooltip of the "copy reference" button of an assignment.</summary>
    public static string CopyReferenceText => Strings.FlowsSetVariableCopyReference;

    /// <summary>Gets a value indicating whether the check rows show a label box (assert nodes).</summary>
    public bool ShowCheckLabel => NodeKind == FlowNodeKind.Assert;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete() => _canvas.DeleteSelectionCommand.Execute(null);

    [RelayCommand]
    private void OpenRequest()
    {
        if (_canvas.Definition.FindNode(_nodeId)?.RequestId is { } id)
        {
            OpenRequestRequested?.Invoke(this, id);
        }
    }

    [RelayCommand]
    private void AddVariable() => Edit(d => d with { Variables = [.. d.Variables, new KeyValueEntry("", "")] }, null, rebuild: true);

    [RelayCommand]
    private void AddCheck() => EditNode(n => n with { Checks = [.. n.Checks, new FlowCheck(FlowValueSources.Status, "", FlowOperators.Equal, "200")] }, "checks", null, rebuild: true);

    [RelayCommand]
    private void AddAssignment() => EditNode(n => n with { Assignments = [.. n.Assignments, new FlowAssignment("", FlowValueSources.Body, "")] }, "assignments", null, rebuild: true);

    partial void OnFlowNameChanged(string value) => Edit(d => d with { Name = value }, "flow/name");

    partial void OnNodeNameChanged(string value) => EditNode(n => n with { Name = value }, "name");

    partial void OnRequestSearchChanged(string value) => RefreshChoices();

    partial void OnSelectedRequestChanged(FlowRequestChoice? value)
    {
        if (value is not null)
        {
            EditNode(n => n with { RequestId = value.Id }, "request");
        }
    }

    partial void OnScriptLanguageChanged(ScriptLanguage value) =>
        EditNode(n => n with { Script = (n.Script ?? ScriptBlock.Empty) with { Language = value } }, "scriptLanguage");

    partial void OnScriptSourceChanged(string value) =>
        EditNode(n => n with { Script = (n.Script ?? ScriptBlock.Empty) with { Source = value } }, "script");

    partial void OnMatchChanged(FlowMatch value) => EditNode(n => n with { Match = value }, "match");

    partial void OnForEachSourceChanged(string value) => EditForEach(f => f with { Source = value }, "forEachSource");

    partial void OnForEachNameChanged(string value) => EditForEach(f => f with { Name = value }, "forEachName");

    partial void OnItemVariableChanged(string value) => EditForEach(f => f with { ItemVariable = value }, "itemVariable");

    partial void OnMaxItemsChanged(int value)
    {
        if (_loading)
        {
            return;
        }

        var valid = value is >= 1 and <= FlowLimits.MaxForEachItems;
        MaxItemsError = valid ? "" : Strings.FlowsMaxItemsRange;
        if (valid)
        {
            EditForEach(f => f with { MaxItems = value }, "maxItems");
        }
    }

    partial void OnDelayMsChanged(int value)
    {
        if (_loading)
        {
            return;
        }

        var valid = value is >= 0 and <= FlowLimits.MaxDelayMs;
        DelayError = valid ? "" : Strings.FlowsDelayRange;
        if (valid)
        {
            EditNode(n => n with { DelayMs = value }, "delayMs");
        }
    }

    private void OnCanvasPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FlowCanvasViewModel.IsReadOnly))
        {
            Refresh();
        }
    }

    // A refused edit (read-only canvas) reloads the controls from the flow so they do not show a value that was not applied.
    private void Edit(Func<FlowDefinition, FlowDefinition> change, string? key, bool rebuild = false)
    {
        if (_loading)
        {
            return;
        }

        if (_canvas.IsReadOnly)
        {
            Refresh();
            return;
        }

        _applying = true;
        try
        {
            _canvas.Apply(change(_canvas.Definition), key);
        }
        finally
        {
            _applying = false;
        }

        if (rebuild)
        {
            Refresh();
        }
    }

    private void EditNode(Func<FlowNode, FlowNode> change, string field, string? subKey = "", bool rebuild = false)
    {
        var id = _nodeId;
        Edit(
            d => d with { Nodes = [.. d.Nodes.Select(n => n.Id == id ? change(n) : n)] },
            subKey is null ? null : $"{id}/{field}{subKey}",
            rebuild);
    }

    private void EditForEach(Func<FlowForEach, FlowForEach> change, string field) =>
        EditNode(n => n with { ForEach = change(n.ForEach ?? new FlowForEach(FlowValueSources.Body, "")) }, field);

    private void OnVariableChanged(FlowVariableRowViewModel row)
    {
        var i = Variables.IndexOf(row);
        Edit(
            d => d with { Variables = [.. d.Variables.Select((v, j) => j == i ? v with { Key = row.Key, Value = row.Value } : v)] },
            $"flow/variables/{i}");
    }

    private void RemoveVariable(FlowVariableRowViewModel row)
    {
        var i = Variables.IndexOf(row);
        Edit(d => d with { Variables = [.. d.Variables.Where((_, j) => j != i)] }, null, rebuild: true);
    }

    private void OnCheckChanged(FlowCheckViewModel row)
    {
        var i = Checks.IndexOf(row);
        EditNode(n => n with { Checks = [.. n.Checks.Select((c, j) => j == i ? row.ToCheck() : c)] }, "checks", $"/{i}");
    }

    private void RemoveCheck(FlowCheckViewModel row)
    {
        var i = Checks.IndexOf(row);
        EditNode(n => n with { Checks = [.. n.Checks.Where((_, j) => j != i)] }, "checks", null, rebuild: true);
    }

    private void OnAssignmentChanged(FlowAssignmentViewModel row)
    {
        var i = Assignments.IndexOf(row);
        EditNode(n => n with { Assignments = [.. n.Assignments.Select((a, j) => j == i ? row.ToAssignment() : a)] }, "assignments", $"/{i}");
    }

    private void RemoveAssignment(FlowAssignmentViewModel row)
    {
        var i = Assignments.IndexOf(row);
        EditNode(n => n with { Assignments = [.. n.Assignments.Where((_, j) => j != i)] }, "assignments", null, rebuild: true);
    }

    private void OnLinkChanged(FlowPortLinkViewModel link)
    {
        if (_loading)
        {
            return;
        }

        if (_canvas.IsReadOnly)
        {
            Refresh();
            return;
        }

        _canvas.SetLink(_nodeId, link.Port, link.SelectedTarget.Id);
    }

    private void Refresh()
    {
        _loading = true;
        try
        {
            var flow = _canvas.Definition;
            var node = _canvas.SelectedEdge is null && _canvas.SelectedNode is { } vm ? flow.FindNode(vm.Id) : null;
            _nodeId = node?.Id ?? Guid.Empty;
            Mode = _canvas.SelectedEdge is not null ? FlowInspectorMode.Edge : node is not null ? FlowInspectorMode.Node : FlowInspectorMode.Flow;
            EdgeText = _canvas.SelectedEdge?.AccessibleName ?? "";
            NodeKind = node?.Kind;
            OnPropertyChanged(nameof(ShowCheckLabel));
            CanDelete = !_canvas.IsReadOnly && (Mode == FlowInspectorMode.Edge || (node is not null && node.Kind != FlowNodeKind.Start));
            FlowName = flow.Name;
            Rebuild(Variables, flow.Variables.Select(v => new FlowVariableRowViewModel(v.Key, v.Value, OnVariableChanged, RemoveVariable)));
            RefreshIssues();
            LoadInterface(flow);
            LoadContext(flow, node);
            LoadNode(node);
        }
        finally
        {
            _loading = false;
        }
    }

    private void LoadNode(FlowNode? node)
    {
        NodeName = node?.Name ?? "";
        KindText = node is null ? "" : FlowTexts.KindName(node.Kind);
        SelectedRequest = node?.RequestId is { } rid && _canvas.Requests.Find(rid) is { } item ? ToChoice(item) : null;
        RequestSearch = "";
        RefreshChoices();
        ScriptLanguage = node?.Script?.Language ?? ScriptLanguage.JavaScript;
        ScriptSource = node?.Script?.Source ?? "";
        Match = node?.Match ?? FlowMatch.All;
        var forEach = node?.ForEach;
        ForEachSource = forEach?.Source ?? FlowValueSources.Body;
        ForEachName = forEach?.Name ?? "";
        ItemVariable = forEach?.ItemVariable ?? "";
        MaxItems = forEach?.MaxItems ?? FlowLimits.DefaultForEachItems;
        MaxItemsError = "";
        DelayMs = node?.DelayMs ?? 0;
        DelayError = "";
        Rebuild(Checks, (node?.Checks ?? []).Select(c => new FlowCheckViewModel(c, OnCheckChanged, RemoveCheck, FieldContext)));
        Rebuild(Assignments, (node?.Assignments ?? []).Select(a => new FlowAssignmentViewModel(a, OnAssignmentChanged, RemoveAssignment, FieldContext, _copy)));
        LoadSubFlow(node);
        RefreshLinks();
    }

    // One context per selected node: what a node can reference depends on where it sits in the graph.
    private void LoadContext(FlowDefinition flow, FlowNode? node)
    {
        FieldContext?.IsActive = false;
        FieldContext = _scopes is null || node is null
            ? null
            : new VariableContext(
                FlowVariableScope.PayloadRequestId(flow, node.Id),
                _scopes,
                FlowVariableScope.For(flow, node.Id, _canvas.Flows, _canvas.Requests, _lastRun?.Invoke(flow.Id)),
                FlowVariableScope.NotBefore(flow, node.Id, _canvas.Flows, _canvas.Requests))
            { IsActive = true };
    }

    /// <summary>Reloads the form, for instance after a run so the variables it saw are offered.</summary>
    public void Reload() => Refresh();

    private void RefreshIssues()
    {
        IReadOnlyList<FlowIssueRow> rows = _nodeId == Guid.Empty ? [] : _canvas.IssuesOf(_nodeId);
        if (!NodeIssues.SequenceEqual(rows))
        {
            Rebuild(NodeIssues, rows);
        }
    }

    private void RefreshLinks()
    {
        var wasLoading = _loading;
        _loading = true;
        try
        {
            var flow = _canvas.Definition;
            var node = Mode == FlowInspectorMode.Node ? flow.FindNode(_nodeId) : null;
            var links = new List<FlowPortLinkViewModel>();
            if (node is not null)
            {
                var none = new FlowLinkChoice(null, Strings.FlowsInspectorNoLink);
                List<FlowLinkChoice> choices = [none, .. flow.Nodes.Where(n => FlowPorts.HasInput(n.Kind)).Select(n => new FlowLinkChoice(n.Id, n.Name))];
                foreach (var port in FlowPorts.OutputsOf(node.Kind))
                {
                    var edges = flow.Edges.Where(e => e.From == node.Id && e.Port == port).ToList();
                    var selected = edges.Count > 0 ? choices.FirstOrDefault(c => c.Id == edges[0].To) ?? none : none;
                    links.Add(new FlowPortLinkViewModel(port, choices, selected, edges.Count, OnLinkChanged));
                }
            }

            Rebuild(Links, links);
        }
        finally
        {
            _loading = wasLoading;
        }
    }

    private void RefreshChoices()
    {
        var search = RequestSearch;
        Rebuild(
            RequestChoices,
            _canvas.Requests.All
                .Select(ToChoice)
                .Where(c => search.Length == 0 || c.Path.Contains(search, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.Path, StringComparer.OrdinalIgnoreCase));
    }

    private static FlowRequestChoice ToChoice(RunItem item) =>
        new(item.Request.Id, item.Path.Length == 0 ? item.Request.Name : $"{item.Path}/{item.Request.Name}", item.Request.Method.ToText());

    private static void Rebuild<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }
}
