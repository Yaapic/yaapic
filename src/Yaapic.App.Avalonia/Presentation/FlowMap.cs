using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Yaapic.Core.Flows;
using Yaapic.Domain.Flows;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.Avalonia.Presentation;

/// <summary>
/// Converters of the Flows view (twin of the WinUI <c>FlowMap</c>): enums are compared here so the XAML binds to booleans, brushes and text.
/// </summary>
public static class FlowMap
{
    /// <summary>Gets a converter that is true in <see cref="FlowInspectorMode.Flow"/> mode.</summary>
    public static FuncValueConverter<FlowInspectorMode, bool> IsFlowMode { get; } = new(m => m == FlowInspectorMode.Flow);

    /// <summary>Gets a converter that is true in <see cref="FlowInspectorMode.Node"/> mode.</summary>
    public static FuncValueConverter<FlowInspectorMode, bool> IsNodeMode { get; } = new(m => m == FlowInspectorMode.Node);

    /// <summary>Gets a converter that is true in <see cref="FlowInspectorMode.Edge"/> mode.</summary>
    public static FuncValueConverter<FlowInspectorMode, bool> IsEdgeMode { get; } = new(m => m == FlowInspectorMode.Edge);

    /// <summary>Gets a converter that is true for a request node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> IsRequest { get; } = new(k => k == FlowNodeKind.Request);

    /// <summary>Gets a converter that is true for a script node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> IsScript { get; } = new(k => k == FlowNodeKind.Script);

    /// <summary>Gets a converter that is true for a condition node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> IsCondition { get; } = new(k => k == FlowNodeKind.Condition);

    /// <summary>Gets a converter that is true for a condition or assert node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> HasChecks { get; } = new(k => k is FlowNodeKind.Condition or FlowNodeKind.Assert);

    /// <summary>Gets a converter that is true for a for-each node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> IsForEach { get; } = new(k => k == FlowNodeKind.ForEach);

    /// <summary>Gets a converter that is true for a delay node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> IsDelay { get; } = new(k => k == FlowNodeKind.Delay);

    /// <summary>Gets a converter that is true for a set-variable node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> IsSetVariable { get; } = new(k => k == FlowNodeKind.SetVariable);

    /// <summary>Gets a converter that is true for a sub-flow node.</summary>
    public static FuncValueConverter<FlowNodeKind?, bool> IsSubFlow { get; } = new(k => k == FlowNodeKind.Flow);

    /// <summary>Gets a converter that is true for a count above zero.</summary>
    public static FuncValueConverter<int, bool> Positive { get; } = new(n => n > 0);

    /// <summary>Gets a converter from a results filter to the index of its chip.</summary>
    public static FuncValueConverter<FlowStepFilter, int> FilterIndex { get; } = new(f => (int)f);

    /// <summary>Gets a converter from a step outcome to the brush of its badge.</summary>
    public static FuncValueConverter<FlowStepOutcome, IBrush?> Outcome { get; } = new(o => BrushMap.Get(o switch
    {
        FlowStepOutcome.Passed => "YaapicSuccessBrush",
        FlowStepOutcome.Failed or FlowStepOutcome.Error => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    }));

    /// <summary>Gets a converter from the last run outcome of a flow to its list glyph (the item adds the text as name and tooltip).</summary>
    public static FuncValueConverter<FlowListRun, string> LastRunGlyph { get; } = new(r => r switch
    {
        FlowListRun.Passed => "✓",
        FlowListRun.Failed => "✕",
        _ => "■",
    });

    /// <summary>Gets a converter from the last run outcome of a flow to the brush of its glyph.</summary>
    public static FuncValueConverter<FlowListRun, IBrush?> LastRunBrush { get; } = new(r => BrushMap.Get(r switch
    {
        FlowListRun.Passed => "YaapicSuccessBrush",
        FlowListRun.Failed => "YaapicDangerBrush",
        _ => "YaapicTextSecondaryBrush",
    }));

    /// <summary>Gets a converter from an issue severity to its glyph.</summary>
    public static FuncValueConverter<FlowIssueSeverity, string> IssueGlyph { get; } = new(s => s == FlowIssueSeverity.Error ? "✕" : "⚠");

    /// <summary>Gets a converter from an issue severity to the brush of its glyph.</summary>
    public static FuncValueConverter<FlowIssueSeverity, IBrush?> IssueBrush { get; } =
        new(s => BrushMap.Get(s == FlowIssueSeverity.Error ? "YaapicDangerBrush" : "YaapicWarningBrush"));

    /// <summary>Gets a converter from a test result to the brush of its symbol.</summary>
    public static FuncValueConverter<bool, IBrush?> TestBrush { get; } = new(p => BrushMap.Get(p ? "YaapicSuccessBrush" : "YaapicDangerBrush"));

    /// <summary>Gets a converter from an indent to the left margin of a results row.</summary>
    public static FuncValueConverter<double, Thickness> Indent { get; } = new(i => new Thickness(i, 0, 0, 0));

    /// <summary>Gets a converter from an expanded flag to the chevron of a results row.</summary>
    public static FuncValueConverter<bool, string> Chevron { get; } = new(e => e ? "▾" : "▸");

    /// <summary>Gets the glyph of the results header button: down while the results are open (collapse), up while collapsed (expand).</summary>
    public static FuncValueConverter<bool, string> ResultsChevron { get; } = new(e => e ? "⌄" : "⌃");

    /// <summary>Gets a converter from a required flag to the marker appended to an input name.</summary>
    public static FuncValueConverter<bool, string> RequiredMarker { get; } = new(r => r ? " *" : "");
}
