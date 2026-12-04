using System.Globalization;
using Yaapic.Core.Flows;
using Yaapic.Core.Responses;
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
/// <param name="step">The step result.</param>
public sealed class FlowStepRowViewModel(FlowStepResult step)
{
    /// <summary>Gets the step result.</summary>
    public FlowStepResult Step { get; } = step ?? throw new ArgumentNullException(nameof(step));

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
