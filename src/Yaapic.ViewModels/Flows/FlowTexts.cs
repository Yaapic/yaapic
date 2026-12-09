using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>The display texts of flow nodes and ports.</summary>
public static class FlowTexts
{
    /// <summary>Gets the display name of a node kind, also the default name of a new node.</summary>
    /// <param name="kind">The node kind.</param>
    /// <returns>The localized kind name.</returns>
    public static string KindName(FlowNodeKind kind) => kind switch
    {
        FlowNodeKind.Start => Strings.FlowsKindStart,
        FlowNodeKind.End => Strings.FlowsKindEnd,
        FlowNodeKind.Request => Strings.FlowsKindRequest,
        FlowNodeKind.Script => Strings.FlowsKindScript,
        FlowNodeKind.Condition => Strings.FlowsKindCondition,
        FlowNodeKind.ForEach => Strings.FlowsKindForEach,
        FlowNodeKind.Delay => Strings.FlowsKindDelay,
        FlowNodeKind.SetVariable => Strings.FlowsKindSetVariable,
        FlowNodeKind.Assert => Strings.FlowsKindAssert,
        FlowNodeKind.Flow => Strings.FlowsKindFlow,
        _ => kind.ToString(),
    };

    /// <summary>Picks the singular or plural text for a count: singular for 1 in English, for 0 and 1 in French.</summary>
    /// <param name="n">The count.</param>
    /// <param name="one">The singular text.</param>
    /// <param name="other">The plural text.</param>
    /// <returns>The text to show.</returns>
    public static string Count(int n, string one, string other) =>
        n == 1 || (n == 0 && Localizer.Current == UiLanguage.French) ? one : other;

    /// <summary>Gets the display label of an output port.</summary>
    /// <param name="port">The port name, for example <see cref="FlowPorts.Error"/>.</param>
    /// <returns>The localized label; the port name itself when it is unknown.</returns>
    public static string PortLabel(string port) => port switch
    {
        FlowPorts.Out => Strings.FlowsPortOut,
        FlowPorts.Error => Strings.FlowsPortError,
        FlowPorts.True => Strings.FlowsPortTrue,
        FlowPorts.False => Strings.FlowsPortFalse,
        FlowPorts.Item => Strings.FlowsPortItem,
        FlowPorts.Done => Strings.FlowsPortDone,
        FlowPorts.Pass => Strings.FlowsPortPass,
        FlowPorts.Fail => Strings.FlowsPortFail,
        _ => port,
    };

    /// <summary>Gets the display name of a value source.</summary>
    /// <param name="source">The source, for example <see cref="FlowValueSources.Header"/>.</param>
    /// <returns>The localized name; the source itself when it is unknown.</returns>
    public static string SourceName(string source) => source switch
    {
        FlowValueSources.Status => Strings.FlowsSourceStatus,
        FlowValueSources.Header => Strings.FlowsSourceHeader,
        FlowValueSources.Body => Strings.FlowsSourceBody,
        FlowValueSources.Variable => Strings.FlowsSourceVariable,
        FlowValueSources.Text => Strings.FlowsSourceText,
        _ => source,
    };

    /// <summary>Gets the hint of the name box that goes with a value source: what the box expects.</summary>
    /// <param name="source">The source, for example <see cref="FlowValueSources.Body"/>.</param>
    /// <returns>Header name, JSON path, variable name or template; empty for the status, which reads no name.</returns>
    public static string NameHint(string? source) => source switch
    {
        FlowValueSources.Header => Strings.FlowsHintHeader,
        FlowValueSources.Body => Strings.FlowsHintBody,
        FlowValueSources.Variable => Strings.FlowsHintVariable,
        FlowValueSources.Text => Strings.FlowsHintText,
        _ => "",
    };

    /// <summary>Tells whether the name box of a source gets variable colouring and <c>{{</c> suggestions.</summary>
    /// <param name="source">The source.</param>
    /// <returns><see langword="true"/> for the text source (a template) and the variable source (a name, which may be typed as <c>{{name}}</c>).</returns>
    public static bool NameTakesVariables(string? source) => source is FlowValueSources.Text or FlowValueSources.Variable;

    /// <summary>Gets the display name of a check operator.</summary>
    /// <param name="op">The operator, for example <see cref="FlowOperators.Contains"/>.</param>
    /// <returns>The localized name; the operator itself when it is unknown.</returns>
    public static string OperatorName(string op) => op switch
    {
        FlowOperators.Equal => Strings.FlowsOperatorEquals,
        FlowOperators.NotEqual => Strings.FlowsOperatorNotEquals,
        FlowOperators.Contains => Strings.FlowsOperatorContains,
        FlowOperators.NotContains => Strings.FlowsOperatorNotContains,
        FlowOperators.Matches => Strings.FlowsOperatorMatches,
        FlowOperators.Exists => Strings.FlowsOperatorExists,
        FlowOperators.Missing => Strings.FlowsOperatorMissing,
        FlowOperators.GreaterThan => Strings.FlowsOperatorGreaterThan,
        FlowOperators.LessThan => Strings.FlowsOperatorLessThan,
        _ => op,
    };

    /// <summary>Gets the muted second line of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="requests">Finds the request of a request node.</param>
    /// <param name="flows">The workspace flows, to name the called flow of a flow node.</param>
    /// <returns>The summary; <see cref="Strings.FlowsMissingRequest"/> for a request node whose request is unknown, <see cref="Strings.FlowsMissingFlow"/> for a flow node whose flow is unknown.</returns>
    public static string Summary(FlowNode node, IFlowRequestResolver requests, IReadOnlyList<FlowDefinition> flows)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(flows);
        return node.Kind switch
        {
            FlowNodeKind.Request => FindRequest(node, requests) is { } item
                ? $"{item.Request.Method.ToText()} {item.Request.Name}"
                : Strings.FlowsMissingRequest,
            FlowNodeKind.Script => node.Script?.Language == ScriptLanguage.Lua ? "Lua" : "JavaScript",
            FlowNodeKind.Condition or FlowNodeKind.Assert => FirstAndMore(node.Checks.Where(c => c.Enabled).Select(FlowValueReader.CheckLabel).ToList()),
            FlowNodeKind.ForEach => node.ForEach is { } f ? $"{f.Source} {f.Name}".TrimEnd() : "",
            FlowNodeKind.Delay => $"{node.DelayMs} ms",
            FlowNodeKind.SetVariable => FirstAndMore([.. node.Assignments.Select(a => a.Variable)]),
            FlowNodeKind.Flow => node.FlowId is null ? "" : FindFlow(node, flows)?.Name ?? Strings.FlowsMissingFlow,
            _ => "",
        };
    }

    /// <summary>Gets a value indicating whether a node is a request node whose request is unknown.</summary>
    /// <param name="node">The node.</param>
    /// <param name="requests">Finds the request of a request node.</param>
    /// <returns><see langword="true"/> for a request node without a known request.</returns>
    public static bool IsMissingRequest(FlowNode node, IFlowRequestResolver requests)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(requests);
        return node.Kind == FlowNodeKind.Request && FindRequest(node, requests) is null;
    }

    /// <summary>Gets a value indicating whether a node is a flow node whose called flow is unknown.</summary>
    /// <param name="node">The node.</param>
    /// <param name="flows">The workspace flows.</param>
    /// <returns><see langword="true"/> for a flow node with a flow id that matches no flow.</returns>
    public static bool IsMissingFlow(FlowNode node, IReadOnlyList<FlowDefinition> flows)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(flows);
        return node.Kind == FlowNodeKind.Flow && node.FlowId is not null && FindFlow(node, flows) is null;
    }

    private static FlowDefinition? FindFlow(FlowNode node, IReadOnlyList<FlowDefinition> flows) =>
        flows.FirstOrDefault(f => f.Id == node.FlowId);

    private static RunItem? FindRequest(FlowNode node, IFlowRequestResolver requests) =>
        node.RequestId is { } id ? requests.Find(id) : null;

    private static string FirstAndMore(List<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        _ => $"{items[0]} (+{items.Count - 1})",
    };
}
