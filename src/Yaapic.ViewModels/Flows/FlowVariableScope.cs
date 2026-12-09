using Yaapic.Core.Flows;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Flows;

/// <summary>
/// Lists, from the flow definition (no run needed), the flow variables a node can reference as <c>{{name}}</c>: the loop item and index
/// of the for-each nodes the node sits in, the flow inputs, the initial variables, then what upstream nodes set (set-variable targets,
/// sub-flow outputs, literal names of <c>yaapic.variables.set</c> calls in scripts), nearest first, then the other variables seen in the
/// last run. Mirrors what <c>FlowRunner</c> writes to the flow variables.
/// </summary>
public static class FlowVariableScope
{
    /// <summary>Lists the flow variables of a node, each name once, in the order they are offered.</summary>
    /// <param name="flow">The flow.</param>
    /// <param name="nodeId">The node whose fields are edited.</param>
    /// <param name="flows">The workspace flows, to find the outputs of called flows.</param>
    /// <param name="requests">Finds the saved requests of request nodes, whose scripts may set variables; <see langword="null"/> skips them.</param>
    /// <param name="lastRun">The final variables of the last run of the flow; names set only by nodes that do not run before this one are left out.</param>
    /// <returns>The suggestions; their scope is <see cref="VariableScopeKind.Data"/>, the layer flow variables use at run time.</returns>
    public static IReadOnlyList<VariableSuggestion> For(
        FlowDefinition flow, Guid nodeId, IReadOnlyList<FlowDefinition> flows, IFlowRequestResolver? requests = null, IReadOnlyList<FlowVariableValue>? lastRun = null)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(flows);
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<VariableSuggestion> all = [];

        void Add(string name, string origin, string preview, bool isSecret = false)
        {
            name = FlowVariableNames.Normalize(name);
            if (name.Length > 0 && seen.Add(name))
            {
                all.Add(new VariableSuggestion(name, VariableScopeKind.Data, origin, isSecret ? "" : Shorten(preview), isSecret, true));
            }
        }

        var upstream = Upstream(flow, nodeId);
        foreach (var loop in upstream.Where(n => n.Kind == FlowNodeKind.ForEach && n.ForEach is not null && IsInLoop(flow, n, nodeId)))
        {
            var origin = Strings.FlowsScopeLoop(loop.Name);
            var item = FlowVariableNames.Normalize(loop.ForEach!.ItemVariable);
            if (item.Length == 0)
            {
                continue;
            }

            Add(item, origin, Strings.FlowsScopeLoopItem);
            Add(item + "Index", origin, Strings.FlowsScopeLoopIndex);
        }

        foreach (var input in flow.Inputs)
        {
            Add(input.Name, Strings.FlowsScopeInput, input.Default ?? Strings.FlowsInspectorRequired);
        }

        foreach (var variable in flow.Variables.Where(v => v.Enabled))
        {
            Add(variable.Key, Strings.FlowsScopeVariable, variable.Value, variable.IsSecret);
        }

        foreach (var node in upstream)
        {
            foreach (var (name, origin, preview) in Sets(node, flows, requests))
            {
                Add(name, origin, preview);
            }
        }

        if (lastRun is { Count: > 0 })
        {
            var later = NotBefore(flow, nodeId, flows, requests);
            foreach (var value in lastRun.Where(v => !later.ContainsKey(v.Name)))
            {
                Add(value.Name, value.SetBy is { } by ? Strings.FlowsScopeLastRunBy(by) : Strings.FlowsScopeLastRun, value.Value, value.IsSecret);
            }
        }

        return all;
    }

    /// <summary>
    /// Lists the variables the flow sets only in nodes that do not run before a node (later, or on another branch), with the reason to show
    /// on an unresolved <c>{{name}}</c>: the variable exists in the flow but has no value yet at that node.
    /// </summary>
    /// <param name="flow">The flow.</param>
    /// <param name="nodeId">The node whose fields are edited.</param>
    /// <param name="flows">The workspace flows, to find the outputs of called flows.</param>
    /// <param name="requests">Finds the saved requests of request nodes; <see langword="null"/> skips them.</param>
    /// <returns>The reason per variable name; names the node can already reference are left out.</returns>
    public static IReadOnlyDictionary<string, string> NotBefore(FlowDefinition flow, Guid nodeId, IReadOnlyList<FlowDefinition> flows, IFlowRequestResolver? requests = null)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(flows);
        HashSet<string> known = [.. For(flow, nodeId, flows, requests).Select(s => s.Name)];
        HashSet<Guid> upstream = [.. Upstream(flow, nodeId).Select(n => n.Id)];
        Dictionary<string, string> reasons = new(StringComparer.Ordinal);
        foreach (var node in flow.Nodes.Where(n => n.Id != nodeId))
        {
            if (upstream.Contains(node.Id))
            {
                continue;
            }

            var item = FlowVariableNames.Normalize(node.ForEach?.ItemVariable);
            IEnumerable<string> names = node.Kind == FlowNodeKind.ForEach
                ? item.Length > 0 ? [item, item + "Index"] : []
                : Sets(node, flows, requests).Select(s => FlowVariableNames.Normalize(s.Name));
            foreach (var name in names.Where(n => n.Length > 0 && !known.Contains(n)))
            {
                reasons.TryAdd(name, Strings.FlowsScopeNotBefore(node.Name));
            }
        }

        return reasons;
    }

    /// <summary>Finds the request whose variable scopes a node sees: the nearest upstream request node, as its response is the payload.</summary>
    /// <param name="flow">The flow.</param>
    /// <param name="nodeId">The node.</param>
    /// <returns>The request id, or <see cref="Guid.Empty"/> when no request node comes before the node.</returns>
    /// <remarks>shortcut: with several paths the nearest request wins, while the run uses the one of the path taken; good enough for hints.</remarks>
    public static Guid PayloadRequestId(FlowDefinition flow, Guid nodeId)
    {
        ArgumentNullException.ThrowIfNull(flow);
        return Upstream(flow, nodeId).FirstOrDefault(n => n is { Kind: FlowNodeKind.Request, RequestId: not null })?.RequestId ?? Guid.Empty;
    }

    // What a node writes to the flow variables when it runs, except the loop variables of a for-each node.
    // shortcut: the scripts of the folders and collection around a request are not scanned; the last run still reveals what they set.
    private static IEnumerable<(string Name, string Origin, string Preview)> Sets(FlowNode node, IReadOnlyList<FlowDefinition> flows, IFlowRequestResolver? requests)
    {
        switch (node.Kind)
        {
            case FlowNodeKind.SetVariable:
                foreach (var assignment in node.Assignments)
                {
                    yield return (assignment.Variable, Strings.FlowsScopeSetBy(node.Name), $"{FlowTexts.SourceName(assignment.Source)} {assignment.Name}".TrimEnd());
                }

                break;
            case FlowNodeKind.Flow when flows.FirstOrDefault(f => f.Id == node.FlowId) is { } called:
                foreach (var output in called.Outputs)
                {
                    // An empty mapping means "not copied"; no mapping means "same name" (FlowRunner.SubFlowAsync).
                    var target = node.Outputs.FirstOrDefault(o => o.Output == output.Name)?.Variable ?? output.Name;
                    yield return (target, Strings.FlowsScopeOutputOf(node.Name), called.Name);
                }

                break;
            case FlowNodeKind.Script:
                foreach (var name in ScriptVariableNames.FindSets(node.Script?.Source))
                {
                    yield return (name, Strings.FlowsScopeScriptOf(node.Name), Strings.FlowsScopeScriptValue);
                }

                break;
            case FlowNodeKind.Request when node.RequestId is { } id && requests?.Find(id) is { } item:
                foreach (var name in ScriptVariableNames.FindSets(item.Request.Scripts.PreRequest.Source)
                    .Concat(ScriptVariableNames.FindSets(item.Request.Scripts.PostResponse.Source)))
                {
                    yield return (name, Strings.FlowsScopeScriptOf(node.Name), Strings.FlowsScopeScriptValue);
                }

                break;
        }
    }

    // The nodes the node can be reached from, nearest first (breadth-first on reversed edges). The node itself is included only on a cycle.
    private static List<FlowNode> Upstream(FlowDefinition flow, Guid nodeId)
    {
        List<FlowNode> found = [];
        HashSet<Guid> visited = [];
        Queue<Guid> queue = new([nodeId]);
        while (queue.TryDequeue(out var id))
        {
            foreach (var edge in flow.Edges.Where(e => e.To == id))
            {
                if (visited.Add(edge.From) && flow.FindNode(edge.From) is { } node)
                {
                    found.Add(node);
                    queue.Enqueue(node.Id);
                }
            }
        }

        return found;
    }

    // Whether the node is reached from the item port of a for-each node, without passing through the for-each again.
    private static bool IsInLoop(FlowDefinition flow, FlowNode loop, Guid nodeId)
    {
        HashSet<Guid> visited = [loop.Id];
        Queue<Guid> queue = new(flow.Edges.Where(e => e.From == loop.Id && e.Port == FlowPorts.Item).Select(e => e.To));
        while (queue.TryDequeue(out var id))
        {
            if (id == nodeId)
            {
                return true;
            }

            if (visited.Add(id))
            {
                foreach (var edge in flow.Edges.Where(e => e.From == id))
                {
                    queue.Enqueue(edge.To);
                }
            }
        }

        return false;
    }

    private static string Shorten(string value) => value.Length <= 40 ? value : value[..40] + "…";
}
