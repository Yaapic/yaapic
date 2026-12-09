using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
using Yaapic.Core.Responses;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>Running the selected flow: run, stop, progress on the canvas, the results panel and the report exports (ADR 0032).</summary>
public sealed partial class FlowsViewModel
{
    private CancellationTokenSource? _cts;
    private bool _selectingFromCanvas;
    private bool _syncingRuns;
    private readonly FlowRunHistory _history = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    [NotifyCanExecuteChangedFor(nameof(SendAgainCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(NewFlowCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportJsonCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportJUnitCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportFlowsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportFlowCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportAllFlowsCommand))]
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
    [NotifyCanExecuteChangedFor(nameof(SendAgainCommand))]
    private FlowStepRowViewModel? _selectedStep;

    /// <summary>Gets the runs of the selected flow kept for the session (at most five), newest first, for the run picker.</summary>
    public ObservableCollection<FlowRunChoice> RunChoices { get; } = [];

    /// <summary>Gets or sets the run the results panel shows; picking another one shows that run.</summary>
    [ObservableProperty]
    private FlowRunChoice? _selectedRun;

    /// <summary>Gets a value indicating whether the run picker has something to pick (more than one kept run).</summary>
    public bool HasRunChoices => RunChoices.Count > 1;

    partial void OnSelectedRunChanged(FlowRunChoice? value)
    {
        if (!_syncingRuns && !IsRunning && value is not null && !ReferenceEquals(value.Result, Result))
        {
            Display(value.Result);
        }
    }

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

        _history.Add(result);
        item?.LastRun = FlowRunChoice.ListRun(result);
        ApplyResult(result);
        Inspector.Reload();
    }

    // The final variables of the newest run of a flow, which the inspector offers as "seen in the last run".
    private IReadOnlyList<FlowVariableValue> LastRunVariables(Guid flowId) => _history.Get(flowId).FirstOrDefault()?.Variables ?? [];

    /// <summary>
    /// Lists the flow variables a request node of the open flow sees, so the request editor can offer and colour them when the request is
    /// opened from the flow; the first node that sends the request is used.
    /// </summary>
    /// <param name="requestId">The saved request id.</param>
    /// <returns>The suggestions and the reasons of the names set only after the node; empty when no node of the open flow sends the request.</returns>
    public (IReadOnlyList<Requests.VariableSuggestion> Variables, IReadOnlyDictionary<string, string> Reasons) FlowVariablesFor(Guid requestId)
    {
        var flow = Canvas.Definition;
        if (flow.Nodes.FirstOrDefault(n => n.Kind == FlowNodeKind.Request && n.RequestId == requestId) is not { } node)
        {
            return ([], new Dictionary<string, string>());
        }

        return (
            FlowVariableScope.For(flow, node.Id, Canvas.Flows, Canvas.Requests, LastRunVariables(flow.Id)),
            FlowVariableScope.NotBefore(flow, node.Id, Canvas.Flows, Canvas.Requests));
    }

    // Shows a finished run on the canvas and in the panel: used at the end of a run, whose rows came live, and by Display.
    private void ApplyResult(FlowRunResult result)
    {
        Canvas.EndRun(result.Status);
        Result = result;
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
        RefreshRunChoices(result);
    }

    // Shows a kept run: its rows, canvas marks, variables and summary replace the current ones.
    private void Display(FlowRunResult result)
    {
        SelectedStep = null;
        Steps.Clear();
        Canvas.ResetRunState();
        HashSet<int> parents = [.. result.Steps.Select(static r => r.ParentIndex).OfType<int>()];
        foreach (var step in result.Steps)
        {
            if (step.Depth == 0)
            {
                Canvas.MarkStep(step);
            }

            Steps.Add(new FlowStepRowViewModel(step, ToggleRow) { HasChildren = parents.Contains(step.Index) });
        }

        RefreshVisible();
        ApplyResult(result);
    }

    private void RefreshRunChoices(FlowRunResult current)
    {
        _syncingRuns = true;
        try
        {
            RunChoices.Clear();
            foreach (var run in _history.Get(current.FlowId))
            {
                RunChoices.Add(new FlowRunChoice(run));
            }

            SelectedRun = RunChoices.FirstOrDefault(c => ReferenceEquals(c.Result, current)) ?? RunChoices.FirstOrDefault();
            OnPropertyChanged(nameof(HasRunChoices));
        }
        finally
        {
            _syncingRuns = false;
        }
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

    private bool CanSendAgain() => !IsRunning && SelectedStep?.Step.Request is not null;

    // Sends the request of the selected step alone, with the flow variables the run ended with and the current environment,
    // collection and global variables. Changes are not saved. Only the display changes: the stored run and its reports do not.
    [RelayCommand(CanExecute = nameof(CanSendAgain))]
    private async Task SendAgainAsync()
    {
        if (SelectedStep is not { Step: { Request: { } sent } step } row)
        {
            return;
        }

        if (Canvas.Requests.Find(sent.RequestId) is not { } item)
        {
            _console.AppendSystem(ConsoleLevel.Warn, Strings.FlowRequestMissing(step.NodeName));
            return;
        }

        List<KeyValueEntry> data = [.. (Result?.Variables ?? []).Select(v => new KeyValueEntry(v.Name, v.Value))];
        RunStepResult executed = await _step.ExecuteAsync(
            item, new RunVariableState(), new ScriptRunContext(0, 1, data, InRunner: false), persist: false, limits: null, CancellationToken.None);
        int at = Steps.IndexOf(row);
        if (executed.IsCanceled || at < 0)
        {
            return;
        }

        var result = executed.Result;
        var response = executed.Report.Report?.Result.Response;
        long others = Steps.Sum(r => r == row ? 0L : r.Step.Response?.Body.Length ?? 0);
        int length = Math.Min(response?.Body.Length ?? 0, FlowLimits.MaxKeptResponseBytes);
        var kept = response is not null && others + length <= FlowLimits.MaxKeptResponseBytesPerRun
            ? (length == response.Body.Length ? response : response with { Body = response.Body[..length] })
            : null;
        var updated = new FlowStepRowViewModel(
            step with
            {
                Outcome = FlowStepOutcomes.From(result.Outcome),
                Duration = result.Duration,
                Request = result,
                Tests = result.Tests,
                Console = result.Console,
                Error = result.Error,
                Response = kept,
                IsResponseTruncated = kept is not null && kept.Body.Length < response!.Body.Length,
            },
            ToggleRow)
        { IsExpanded = row.IsExpanded, HasChildren = row.HasChildren, IsVisible = row.IsVisible };
        _console.AppendEntries(result.Console, step.NodeName);
        var wasSelected = SelectedStep == row;
        Steps[at] = updated;
        RefreshVisible();
        if (wasSelected)
        {
            SelectedStep = updated;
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
        RunChoices.Clear();
        SelectedRun = null;
        OnPropertyChanged(nameof(HasRunChoices));
        SelectedStep = null;
        Steps.Clear();
        VisibleSteps.Clear();
        SummaryText = "";
        StatusText = "";
        Canvas.ResetRunState();
    }
}
