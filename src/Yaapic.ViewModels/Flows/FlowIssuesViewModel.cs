using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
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

    /// <summary>Gets the severity the pill shows: the worst one among the issues.</summary>
    public FlowIssueSeverity WorstSeverity => HasErrors ? FlowIssueSeverity.Error : FlowIssueSeverity.Warning;

    /// <summary>Gets the pill text, "2 errors, 1 warning", or an empty text when the flow has no issue.</summary>
    public string SummaryText
    {
        get
        {
            var errors = Issues.Count(i => i.Severity == FlowIssueSeverity.Error);
            var warnings = Issues.Count - errors;
            List<string> parts = [];
            if (errors > 0)
            {
                parts.Add(ErrorsText(errors));
            }

            if (warnings > 0)
            {
                parts.Add(FlowTexts.Count(warnings, Strings.FlowsIssuesWarningsOne(warnings), Strings.FlowsIssuesWarningsOther(warnings)));
            }

            return string.Join(", ", parts);
        }
    }

    /// <summary>Gets a value indicating whether the flow has any issue, which shows the pill.</summary>
    public bool HasIssues => Issues.Count > 0;

    /// <summary>Gets the accessible name of the pill, "Issues: 2 errors, 1 warning".</summary>
    public string ButtonName => Strings.FlowsIssuesButton(SummaryText);

    /// <summary>Gets why the flow cannot run, or an empty text when no error blocks it.</summary>
    public string RunBlockedText => HasErrors ? Strings.FlowsRunBlocked(ErrorsText(Issues.Count(i => i.Severity == FlowIssueSeverity.Error))) : "";

    [RelayCommand]
    private void SelectIssue(FlowIssueRow? row)
    {
        if (row?.NodeId is { } id)
        {
            _canvas.Select(id);
        }
    }

    /// <summary>Builds the display rows of the validation issues of a flow: errors first, then the warnings.</summary>
    /// <param name="flow">The flow.</param>
    /// <param name="flows">The saved flows that flow nodes call.</param>
    /// <param name="requests">Finds the requests named by request nodes.</param>
    /// <returns>The rows.</returns>
    internal static IReadOnlyList<FlowIssueRow> Compute(FlowDefinition flow, IReadOnlyList<FlowDefinition> flows, IFlowRequestResolver requests)
    {
        var rows = FlowValidator.Validate(flow).Concat(FlowValidator.ValidateCalls(flow, flows)).OrderBy(i => i.Severity).Select(i => new FlowIssueRow(i.Severity, Text(i.Code, NodeName(flow, i.NodeId)), i.NodeId)).ToList();
        rows.AddRange(flow.Nodes
            .Where(n => n.Kind == FlowNodeKind.Request && n.RequestId is { } id && requests.Find(id) is null)
            .Select(n => new FlowIssueRow(FlowIssueSeverity.Warning, Text(FlowIssueCodes.RequestNotFound, n.Name), n.Id)));
        return rows;
    }

    private static string ErrorsText(int errors) => FlowTexts.Count(errors, Strings.FlowsIssuesErrorsOne(errors), Strings.FlowsIssuesErrorsOther(errors));

    private void Recompute()
    {
        Issues = _canvas.IssueRows;
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(HasIssues));
        OnPropertyChanged(nameof(WorstSeverity));
        OnPropertyChanged(nameof(ButtonName));
        OnPropertyChanged(nameof(RunBlockedText));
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
