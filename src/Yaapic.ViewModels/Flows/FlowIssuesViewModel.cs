using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Domain.Flows;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>The validation issues of the flow on the canvas, as text (ADR 0031).</summary>
public sealed partial class FlowIssuesViewModel : ObservableObject
{
    private readonly FlowCanvasViewModel _canvas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private IReadOnlyList<FlowIssueRow> _issues = [];

    /// <summary>Initializes a new instance of the <see cref="FlowIssuesViewModel"/> class.</summary>
    /// <param name="canvas">The canvas whose flow is validated.</param>
    public FlowIssuesViewModel(FlowCanvasViewModel canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        _canvas = canvas;
        canvas.DefinitionChanged += (_, _) => Recompute();
        canvas.RequestsChanged += (_, _) => Recompute();
        canvas.FlowsChanged += (_, _) => Recompute();
        Recompute();
    }

    /// <summary>Gets a value indicating whether an issue prevents the flow from running.</summary>
    public bool HasErrors => Issues.Any(i => i.Severity == FlowIssueSeverity.Error);

    [RelayCommand]
    private void SelectIssue(FlowIssueRow? row)
    {
        if (row?.NodeId is { } id)
        {
            _canvas.Select(id);
        }
    }

    private void Recompute()
    {
        var flow = _canvas.Definition;
        var rows = FlowValidator.Validate(flow).Concat(FlowValidator.ValidateCalls(flow, _canvas.Flows)).OrderBy(i => i.Severity).Select(i => new FlowIssueRow(i.Severity, Text(i.Code, NodeName(flow, i.NodeId)), i.NodeId)).ToList();
        rows.AddRange(flow.Nodes
            .Where(n => n.Kind == FlowNodeKind.Request && n.RequestId is { } id && _canvas.Requests.Find(id) is null)
            .Select(n => new FlowIssueRow(FlowIssueSeverity.Warning, Text(FlowIssueCodes.RequestNotFound, n.Name), n.Id)));
        Issues = rows;
    }

    private static string NodeName(FlowDefinition flow, Guid? id) => id is { } g ? flow.FindNode(g)?.Name ?? "" : "";

    private static string Text(string code, string node) => code switch
    {
        FlowIssueCodes.NoStart => Strings.FlowsIssueNoStart,
        FlowIssueCodes.SeveralStarts => Strings.FlowsIssueSeveralStarts,
        FlowIssueCodes.TooManyNodes => Strings.FlowsIssueTooManyNodes,
        FlowIssueCodes.TooManyEdges => Strings.FlowsIssueTooManyEdges,
        FlowIssueCodes.EdgeUnknownNode => Strings.FlowsIssueEdgeUnknownNode,
        FlowIssueCodes.EdgeUnknownPort => Strings.FlowsIssueEdgeUnknownPort,
        FlowIssueCodes.EdgeIntoStart => Strings.FlowsIssueEdgeIntoStart,
        FlowIssueCodes.DuplicateEdge => Strings.FlowsIssueDuplicateEdge,
        FlowIssueCodes.RequestMissingId => Strings.FlowsIssueRequestMissingId(node),
        FlowIssueCodes.ScriptEmpty => Strings.FlowsIssueScriptEmpty(node),
        FlowIssueCodes.ForEachRange => Strings.FlowsIssueForEachRange(node),
        FlowIssueCodes.ForEachItemVariable => Strings.FlowsIssueForEachItemVariable(node),
        FlowIssueCodes.ForEachSource => Strings.FlowsIssueForEachSource(node),
        FlowIssueCodes.DelayRange => Strings.FlowsIssueDelayRange(node),
        FlowIssueCodes.CheckSource => Strings.FlowsIssueCheckSource(node),
        FlowIssueCodes.CheckOperator => Strings.FlowsIssueCheckOperator(node),
        FlowIssueCodes.AssignmentVariable => Strings.FlowsIssueAssignmentVariable(node),
        FlowIssueCodes.AssignmentSource => Strings.FlowsIssueAssignmentSource(node),
        FlowIssueCodes.Unreachable => Strings.FlowsIssueUnreachable(node),
        FlowIssueCodes.ErrorPortOpen => Strings.FlowsIssueErrorPortOpen(node),
        FlowIssueCodes.FailPortOpen => Strings.FlowsIssueFailPortOpen(node),
        FlowIssueCodes.RequestNotFound => Strings.FlowsIssueRequestNotFound(node),
        FlowIssueCodes.SubFlowMissingId => Strings.FlowsIssueSubFlowMissingId(node),
        FlowIssueCodes.InterfaceName => Strings.FlowsIssueInterfaceName,
        FlowIssueCodes.FlowNotFound => Strings.FlowsIssueFlowNotFound(node),
        FlowIssueCodes.SubFlowCycle => Strings.FlowsIssueSubFlowCycle(node),
        FlowIssueCodes.SubFlowInvalid => Strings.FlowsIssueSubFlowInvalid(node),
        FlowIssueCodes.SubFlowInputMissing => Strings.FlowsIssueSubFlowInputMissing(node),
        FlowIssueCodes.SubFlowInputUnknown => Strings.FlowsIssueSubFlowInputUnknown(node),
        FlowIssueCodes.SubFlowOutputUnknown => Strings.FlowsIssueSubFlowOutputUnknown(node),
        _ => code,
    };
}
