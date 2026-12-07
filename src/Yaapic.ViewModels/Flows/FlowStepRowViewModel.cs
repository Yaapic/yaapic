using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
using Yaapic.Core.Responses;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>Which steps the flow results panel shows.</summary>
public enum FlowStepFilter
{
    /// <summary>Every step.</summary>
    All,

    /// <summary>Steps that failed a test or ended in error.</summary>
    Failed,
}

/// <summary>One step of a flow run, as a row of the results panel (ADR 0032).</summary>
public sealed partial class FlowStepRowViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private bool _isVisible = true;

    [ObservableProperty]
    private bool _hasChildren;

    /// <summary>Initializes a new instance of the <see cref="FlowStepRowViewModel"/> class.</summary>
    /// <param name="step">The step result.</param>
    /// <param name="toggle">Called by <see cref="ToggleCommand"/> with this row, or <see langword="null"/> for a row that cannot collapse.</param>
    public FlowStepRowViewModel(FlowStepResult step, Action<FlowStepRowViewModel>? toggle = null)
    {
        Step = step ?? throw new ArgumentNullException(nameof(step));
        ToggleCommand = new RelayCommand(() => toggle?.Invoke(this));
    }

    /// <summary>Gets the step result.</summary>
    public FlowStepResult Step { get; }

    /// <summary>Gets the command that collapses or expands the nested rows.</summary>
    public IRelayCommand ToggleCommand { get; }

    /// <summary>Gets the sub-flow depth of the step (0 at the top level).</summary>
    public int Depth => Step.Depth;

    /// <summary>Gets the left indent of the row, in dip: 16 per depth.</summary>
    public double Indent => Step.Depth * 16d;

    /// <summary>Gets the index of the enclosing <c>flow</c> step, or <see langword="null"/>.</summary>
    public int? ParentIndex => Step.ParentIndex;

    /// <summary>Gets the name of the flow a <c>flow</c> step called, "Missing flow" when it was not found, or an empty text for other kinds.</summary>
    public string CalledFlowText => Step.Kind == FlowNodeKind.Flow ? Step.CalledFlowName ?? Strings.FlowsMissingFlow : "";

    /// <summary>Gets the one-based position of the step, as text.</summary>
    public string Index => (Step.Index + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets the node name.</summary>
    public string NodeName => Step.NodeName;

    /// <summary>Gets the node kind name.</summary>
    public string KindText => FlowTexts.KindName(Step.Kind);

    /// <summary>Gets how the step ended.</summary>
    public FlowStepOutcome Outcome => Step.Outcome;

    /// <summary>Gets the outcome text.</summary>
    public string OutcomeText => Outcome switch
    {
        FlowStepOutcome.Passed => Strings.RunnerOutcomePassed,
        FlowStepOutcome.Failed => Strings.RunnerOutcomeFailed,
        FlowStepOutcome.Error => Strings.RunnerOutcomeError,
        _ => Strings.RunnerOutcomeSkipped,
    };

    /// <summary>Gets the label of the port taken, or an empty text when the run stopped there.</summary>
    public string PortText => Step.Port is { } port ? FlowTexts.PortLabel(port) : "";

    /// <summary>Gets the step duration text.</summary>
    public string DurationText => ResponseText.FormatDuration(Step.Duration);

    /// <summary>Gets the response status code of a request step, or an empty text.</summary>
    public string StatusText => Step.Request?.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? "";

    /// <summary>Gets the test results.</summary>
    public IReadOnlyList<TestResult> Tests => Step.Tests;

    /// <summary>Gets the console lines of the step, as "[level] message".</summary>
    public IReadOnlyList<string> Console =>
        [.. Step.Console.Select(static e => $"[{e.Level.ToString().ToLowerInvariant()}] {e.Message}")];

    /// <summary>Gets the error text, or <see langword="null"/>.</summary>
    public string? Error => Step.Error;

    /// <summary>Gets "index node outcome", which list items expose as their accessible name.</summary>
    /// <returns>The row text.</returns>
    public override string ToString() => $"{Index} {NodeName} {OutcomeText}";

    internal bool Matches(FlowStepFilter filter) =>
        filter == FlowStepFilter.All || Outcome is FlowStepOutcome.Failed or FlowStepOutcome.Error;
}
