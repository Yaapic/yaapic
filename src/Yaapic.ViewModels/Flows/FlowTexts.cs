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
        _ => kind.ToString(),
    };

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

    /// <summary>Gets the muted second line of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="requests">Finds the request of a request node.</param>
    /// <returns>The summary; <see cref="Strings.FlowsMissingRequest"/> for a request node whose request is unknown.</returns>
    public static string Summary(FlowNode node, IFlowRequestResolver requests)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(requests);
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

    private static RunItem? FindRequest(FlowNode node, IFlowRequestResolver requests) =>
        node.RequestId is { } id ? requests.Find(id) : null;

    private static string FirstAndMore(List<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        _ => $"{items[0]} (+{items.Count - 1})",
    };
}
