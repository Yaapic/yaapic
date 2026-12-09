using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
using Yaapic.Core.Responses;
using Yaapic.Core.Runner;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>Running the selected flow: run, stop, progress on the canvas, the results panel and the report exports (ADR 0032).</summary>
public sealed partial class FlowsViewModel
{
    private CancellationTokenSource? _cts;
    private bool _selectingFromCanvas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(NewFlowCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportJsonCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportJUnitCommand))]
    private bool _isRunning;

    [ObservableProperty]
    private bool _keepVariableValues = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyCanExecuteChangedFor(nameof(ExportJsonCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportJUnitCommand))]
    private FlowRunResult? _result;

    [ObservableProperty]
    private FlowStepFilter _filter;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenStepRequestCommand))]
    private FlowStepRowViewModel? _selectedStep;

    [ObservableProperty]
    private string _summaryText = "";

    [ObservableProperty]
    private string _statusText = "";

    /// <summary>Gets or sets a value indicating whether the results panel shows the final flow variables instead of the steps.</summary>
    [ObservableProperty]
    private bool _showVariables;

    /// <summary>Gets the final flow variables of the last run, with their values (secrets masked).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVariables))]
    [NotifyPropertyChangedFor(nameof(VariablesTitle))]
    private IReadOnlyList<FlowVariableRow> _variables = [];

    /// <summary>Gets a value indicating whether the last run left flow variables.</summary>
    public bool HasVariables => Variables.Count > 0;

    /// <summary>Gets the name of the Variables toggle, with the count: "Variables (3)".</summary>
    public string VariablesTitle => $"{Strings.FlowsResultsVariables} ({Variables.Count.ToString(CultureInfo.CurrentCulture)})";

    /// <summary>Gets or sets a value indicating whether the results panel shows its steps and details; kept for the session.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleResultsText))]
    private bool _isResultsExpanded = true;

    /// <summary>Gets the name of <see cref="ToggleResultsCommand"/>: "Hide results" when expanded, "Show results" otherwise.</summary>
    public string ToggleResultsText => IsResultsExpanded ? Strings.FlowsResultsHide : Strings.FlowsResultsShow;

    [RelayCommand]
    private void ToggleResults() => IsResultsExpanded = !IsResultsExpanded;

    /// <summary>Gets a value indicating whether no run is going on.</summary>
    public bool IsIdle => !IsRunning;

    /// <summary>Gets a value indicating whether the panel shows the result of a finished run.</summary>
    public bool HasResult => Result is not null;

    /// <summary>Gets every step of the current run, in execution order.</summary>
    public ObservableCollection<FlowStepRowViewModel> Steps { get; } = [];

    /// <summary>Gets the steps that match <see cref="Filter"/>.</summary>
    public ObservableCollection<FlowStepRowViewModel> VisibleSteps { get; } = [];

    partial void OnFilterChanged(FlowStepFilter value)
    {
        VisibleSteps.Clear();
        foreach (var row in Steps.Where(r => r.IsVisible && r.Matches(value)))
        {
            VisibleSteps.Add(row);
        }
    }

    private void RefreshVisible() => OnFilterChanged(Filter);

    private void ToggleRow(FlowStepRowViewModel row)
    {
        row.IsExpanded = !row.IsExpanded;
        foreach (var r in Steps)
        {
            r.IsVisible = IsShown(r);
        }

        RefreshVisible();
    }

    // A row is shown when no ancestor present in the list is collapsed.
    private bool IsShown(FlowStepRowViewModel row)
    {
        var parent = row.Step.ParentIndex;
        while (parent is { } p && Steps.FirstOrDefault(r => r.Step.Index == p) is { } ancestor)
        {
            if (!ancestor.IsExpanded)
            {
                return false;
            }

            parent = ancestor.Step.ParentIndex;
        }

        return true;
    }

    // Clicking a node after a run selects its last top-level step; the step selection must not reveal the node again.
    private void SelectStepOfSelectedNode()
    {
        if (_selectingFromCanvas || Canvas.SelectedNode is not { } node
            || Steps.LastOrDefault(r => r.Step.NodeId == node.Id && r.Step.Depth == 0) is not { } row)
        {
            return;
        }

        _selectingFromCanvas = true;
        try
        {
            IsResultsExpanded = true;
            if (!row.Matches(Filter))
            {
                Filter = FlowStepFilter.All;
            }

            SelectedStep = row;
        }
        finally
        {
            _selectingFromCanvas = false;
        }
    }

    partial void OnSelectedStepChanged(FlowStepRowViewModel? value)
    {
        if (_selectingFromCanvas)
        {
            return;
        }

        // A nested step selects the flow node of its top-level ancestor.
        var row = value;
        while (row?.Step.ParentIndex is { } parent)
        {
            row = Steps.FirstOrDefault(r => r.Step.Index == parent);
        }

        if (row is not null)
        {
            Canvas.Reveal(row.Step.NodeId);
        }
    }

    private bool CanRun() => HasFlow && !IsRunning && !Issues.HasErrors;

    private bool CanExport() => Result is not null && !IsRunning;

    // Runs the definition on the canvas, saved or not; unsaved edits are run, not saved.
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        var flow = Canvas.Definition;
        var item = _selectedFlow;
        ClearResults();
        IsRunning = true;
        Canvas.IsReadOnly = true;
        using CancellationTokenSource cts = new();
        _cts = cts;
        FlowRunResult result;
        try
        {
            var runner = new FlowRunner(_step, _scripts, Canvas.Requests, _time);
            result = await runner.RunAsync(
                flow, new FlowRunOptions(KeepVariableValues, Flows: new ListFlowResolver(_definitions.Values), KeepDetails: true), new ContextProgress<FlowRunProgress>(OnProgress), cts.Token);
        }
        finally
        {
            _cts = null;
            IsRunning = false;
            Canvas.IsReadOnly = _saved is null;
        }

        Canvas.EndRun(result.Status);
        Result = result;
        item?.LastRun = result.Status switch
        {
            RunStatus.Completed when !result.Steps.Any(s => s.Outcome is FlowStepOutcome.Failed or FlowStepOutcome.Error) => FlowListRun.Passed,
            RunStatus.Canceled => FlowListRun.Canceled,
            _ => FlowListRun.Failed,
        };
        Variables = [.. result.Variables.Select(FlowVariableRow.From)];
        var s = FlowRunSummary.From(result);
        SummaryText = string.Join(" · ",
            FlowTexts.Count(s.Steps, Strings.FlowsSummaryStepsOne(s.Steps), Strings.FlowsSummaryStepsOther(s.Steps)),
            FlowTexts.Count(s.RequestsSent, Strings.FlowsSummaryRequestsOne(s.RequestsSent), Strings.FlowsSummaryRequestsOther(s.RequestsSent)),
            FlowTexts.Count(s.TestsPassed, Strings.FlowsSummaryPassedOne(s.TestsPassed), Strings.FlowsSummaryPassedOther(s.TestsPassed)),
            Strings.FlowsSummaryFailed(s.TestsFailed),
            ResponseText.FormatDuration(s.Duration));
        StatusText = result.Status switch
        {
            RunStatus.Completed => Strings.FlowsStatusCompleted,
            RunStatus.Canceled => Strings.FlowsStatusCanceled,
            _ => Strings.FlowsStatusFailed(result.Error),
        };
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop() => _cts?.Cancel();

    private bool CanOpenStepRequest() => SelectedStep?.Step.Request is not null;

    // Opens the saved request of the selected step, as the inspector's "Open request" does.
    [RelayCommand(CanExecute = nameof(CanOpenStepRequest))]
    private void OpenStepRequest()
    {
        if (SelectedStep?.Step.Request is { } request)
        {
            OpenRequestRequested?.Invoke(this, request.RequestId);
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportJsonAsync() => ExportAsync(FlowReportJson.Write, FlowReportJson.SuggestedFileName);

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportJUnitAsync() => ExportAsync(FlowReportJUnit.Write, FlowReportJUnit.SuggestedFileName);

    private async Task ExportAsync(Func<FlowRunResult, byte[]> write, Func<FlowRunResult, string> name)
    {
        if (Result is { } result)
        {
            await _dialogs.SaveFileAsync(name(result), write(result));
        }
    }

    private void OnProgress(FlowRunProgress p)
    {
        if (p.Depth == 0 && p.RunningNodeId is { } running)
        {
            Canvas.MarkRunning(running);
        }

        if (p.Step is { } step)
        {
            if (step.Depth == 0)
            {
                Canvas.MarkStep(step);
            }

            _console.AppendEntries(step.Console, step.NodeName);
            AddRow(new FlowStepRowViewModel(step, ToggleRow));
        }
    }

    // Rows are kept in step-index order: a flow row ends after its nested rows but sits above them.
    private void AddRow(FlowStepRowViewModel row)
    {
        var at = Steps.Count;
        while (at > 0 && Steps[at - 1].Step.Index > row.Step.Index)
        {
            at--;
        }

        row.HasChildren = Steps.Any(r => r.Step.ParentIndex == row.Step.Index);
        row.IsVisible = IsShown(row);
        Steps.Insert(at, row);
        if (at == Steps.Count - 1 && !row.HasChildren)
        {
            if (row.IsVisible && row.Matches(Filter))
            {
                VisibleSteps.Add(row);
            }
        }
        else
        {
            RefreshVisible();
        }
    }

    private void ClearResults()
    {
        Result = null;
        Variables = [];
        SelectedStep = null;
        Steps.Clear();
        VisibleSteps.Clear();
        SummaryText = "";
        StatusText = "";
        Canvas.ResetRunState();
    }
}
