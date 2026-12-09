using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Yaapic.Core.Flows;
using Yaapic.Domain.Flows;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.WinUI.Presentation;

/// <summary>
/// Maps the Flows view models to visibilities, brushes, glyphs and bindable lists; used through <c>x:Bind</c> function binding
/// (enums are compared here because they cannot cross into XAML under Native AOT).
/// </summary>
public static class FlowMap
{
    /// <summary>Shows the flow page of the inspector.</summary>
    /// <param name="mode">The inspector mode.</param>
    /// <returns>Visible in <see cref="FlowInspectorMode.Flow"/> mode.</returns>
    public static Visibility WhenFlowMode(FlowInspectorMode mode) => Show(mode == FlowInspectorMode.Flow);

    /// <summary>Shows the node page of the inspector.</summary>
    /// <param name="mode">The inspector mode.</param>
    /// <returns>Visible in <see cref="FlowInspectorMode.Node"/> mode.</returns>
    public static Visibility WhenNodeMode(FlowInspectorMode mode) => Show(mode == FlowInspectorMode.Node);

    /// <summary>Shows the edge page of the inspector.</summary>
    /// <param name="mode">The inspector mode.</param>
    /// <returns>Visible in <see cref="FlowInspectorMode.Edge"/> mode.</returns>
    public static Visibility WhenEdgeMode(FlowInspectorMode mode) => Show(mode == FlowInspectorMode.Edge);

    /// <summary>Shows the request settings.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a request node.</returns>
    public static Visibility WhenRequest(FlowNodeKind? kind) => Show(kind == FlowNodeKind.Request);

    /// <summary>Shows the script settings.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a script node.</returns>
    public static Visibility WhenScript(FlowNodeKind? kind) => Show(kind == FlowNodeKind.Script);

    /// <summary>Shows the match mode of a condition.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a condition node.</returns>
    public static Visibility WhenCondition(FlowNodeKind? kind) => Show(kind == FlowNodeKind.Condition);

    /// <summary>Shows the check rows.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a condition or assert node.</returns>
    public static Visibility WhenChecks(FlowNodeKind? kind) => Show(kind is FlowNodeKind.Condition or FlowNodeKind.Assert);

    /// <summary>Shows the for-each settings.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a for-each node.</returns>
    public static Visibility WhenForEach(FlowNodeKind? kind) => Show(kind == FlowNodeKind.ForEach);

    /// <summary>Shows the delay setting.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a delay node.</returns>
    public static Visibility WhenDelay(FlowNodeKind? kind) => Show(kind == FlowNodeKind.Delay);

    /// <summary>Shows the assignment rows.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a set-variable node.</returns>
    public static Visibility WhenSetVariable(FlowNodeKind? kind) => Show(kind == FlowNodeKind.SetVariable);

    /// <summary>Gets the brush of a step outcome badge.</summary>
    /// <param name="outcome">How the step ended.</param>
    /// <returns>Success for passed, danger for failed or error, else the secondary text brush.</returns>
    public static Brush Outcome(FlowStepOutcome outcome) => BrushMap.Themed(outcome switch
    {
        FlowStepOutcome.Passed => "YaapicSuccessBrush",
        FlowStepOutcome.Failed or FlowStepOutcome.Error => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the Segoe Fluent Icons glyph of the last run outcome of a flow (the item adds the text as name and tooltip).</summary>
    /// <param name="run">The last run outcome.</param>
    /// <returns>A check mark, a cross or a stop square.</returns>
    public static string LastRunGlyph(FlowListRun run) => run switch
    {
        FlowListRun.Passed => "\uE73E",
        FlowListRun.Failed => "\uE711",
        _ => "\uE71A",
    };

    /// <summary>Gets the brush of the last run glyph of a flow.</summary>
    /// <param name="run">The last run outcome.</param>
    /// <returns>Success for passed, danger for failed, else the secondary text brush.</returns>
    public static Brush LastRunBrush(FlowListRun run) => BrushMap.Themed(run switch
    {
        FlowListRun.Passed => "YaapicSuccessBrush",
        FlowListRun.Failed => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    });

    /// <summary>Gets the Segoe Fluent Icons glyph of an issue.</summary>
    /// <param name="severity">The issue severity.</param>
    /// <returns>An error badge or a warning sign.</returns>
    public static string IssueGlyph(FlowIssueSeverity severity) => severity == FlowIssueSeverity.Error ? "" : "";

    /// <summary>Gets the brush of an issue icon.</summary>
    /// <param name="severity">The issue severity.</param>
    /// <returns>The danger brush for an error, else the warning brush.</returns>
    public static Brush IssueBrush(FlowIssueSeverity severity) =>
        BrushMap.Themed(severity == FlowIssueSeverity.Error ? "YaapicDangerBrush" : "YaapicWarningBrush");

    /// <summary>Copies the issues into an observable collection (see <see cref="ListMap.Entries"/> for why).</summary>
    /// <param name="issues">The issues of the flow.</param>
    /// <returns>An observable copy.</returns>
    public static ObservableCollection<FlowIssueRow> Issues(IReadOnlyList<FlowIssueRow> issues) => new(issues);

    /// <summary>Copies the final flow variables of a run into an observable collection (see <see cref="ListMap.Entries"/> for why).</summary>
    /// <param name="variables">The flow variables.</param>
    /// <returns>An observable copy.</returns>
    public static ObservableCollection<FlowVariableRow> Variables(IReadOnlyList<FlowVariableRow> variables) => new(variables);

    /// <summary>Copies source or operator choices into an observable collection (see <see cref="ListMap.Entries"/> for why).</summary>
    /// <param name="choices">The choices.</param>
    /// <returns>An observable copy.</returns>
    public static ObservableCollection<FlowChoice> Choices(IReadOnlyList<FlowChoice> choices) => new(choices);

    /// <summary>Copies the targets of a "Next node" picker into an observable collection (see <see cref="ListMap.Entries"/> for why).</summary>
    /// <param name="choices">The targets.</param>
    /// <returns>An observable copy holding the same instances.</returns>
    public static ObservableCollection<FlowLinkChoice> Links(IReadOnlyList<FlowLinkChoice> choices) => new(choices);

    /// <summary>Copies the match modes into an observable collection (see <see cref="ListMap.Entries"/> for why).</summary>
    /// <param name="choices">The match modes.</param>
    /// <returns>An observable copy.</returns>
    public static ObservableCollection<FlowMatchChoice> Matches(IReadOnlyList<FlowMatchChoice> choices) => new(choices);

    /// <summary>Shows the sub-flow settings.</summary>
    /// <param name="kind">The kind of the selected node.</param>
    /// <returns>Visible for a flow node.</returns>
    public static Visibility WhenSubFlow(FlowNodeKind? kind) => Show(kind == FlowNodeKind.Flow);

    /// <summary>Gets the left margin of a results row.</summary>
    /// <param name="indent">The indent in dip.</param>
    /// <returns>A margin with only a left side.</returns>
    public static Thickness Indent(double indent) => new(indent, 0, 0, 0);

    /// <summary>Gets the chevron of the results panel button.</summary>
    /// <param name="expanded">Whether the panel is open.</param>
    /// <returns>A Segoe Fluent chevron glyph: down to hide an open panel, up to show a collapsed one.</returns>
    public static string ResultsChevron(bool expanded) => expanded ? "" : "";

    /// <summary>Gets the row spacing of the results panel.</summary>
    /// <param name="expanded">Whether the panel is open.</param>
    /// <returns>The spacing in dip; none when only the header row is shown.</returns>
    public static double ResultsSpacing(bool expanded) => expanded ? 6 : 0;

    /// <summary>Gets the chevron of a results row that groups nested steps.</summary>
    /// <param name="expanded">Whether the nested rows are shown.</param>
    /// <returns>A Segoe Fluent chevron glyph.</returns>
    public static string Chevron(bool expanded) => expanded ? "" : "";

    /// <summary>Gets the marker appended to the name of a required input.</summary>
    /// <param name="required">Whether the input is required.</param>
    /// <returns>An asterisk with a leading space, or an empty text.</returns>
    public static string RequiredMarker(bool required) => required ? " *" : "";

    private static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
}
