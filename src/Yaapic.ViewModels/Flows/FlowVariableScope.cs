using Yaapic.Core.Variables;
using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Flows;

/// <summary>
/// Lists, from the flow definition alone (no run), the flow variables a node can reference as <c>{{name}}</c>: the flow inputs,
/// the initial variables, the loop item and index of the for-each nodes the node sits in, then what upstream nodes set
/// (set-variable targets, sub-flow outputs), nearest first. Mirrors what <c>FlowRunner</c> writes to the flow variables.
/// </summary>
/// <remarks>Variables written by scripts (request or script nodes) are not known statically, so they are not listed.</remarks>
public static class FlowVariableScope
{
    /// <summary>Lists the flow variables of a node, each name once, in the order they are offered.</summary>
    /// <param name="flow">The flow.</param>
    /// <param name="nodeId">The node whose fields are edited.</param>
    /// <param name="flows">The workspace flows, to find the outputs of called flows.</param>
    /// <returns>The suggestions; their scope is <see cref="VariableScopeKind.Data"/>, the layer flow variables use at run time.</returns>
    public static IReadOnlyList<VariableSuggestion> For(FlowDefinition flow, Guid nodeId, IReadOnlyList<FlowDefinition> flows)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(flows);
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<VariableSuggestion> all = [];

        void Add(string name, string origin, string preview, bool isSecret = false)
        {
            if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
            {
                all.Add(new VariableSuggestion(name, VariableScopeKind.Data, origin, isSecret ? "" : Shorten(preview), isSecret, true));
            }
        }

        var upstream = Upstream(flow, nodeId);
        foreach (var loop in upstream.Where(n => n.Kind == FlowNodeKind.ForEach && n.ForEach is not null && IsInLoop(flow, n, nodeId)))
        {
            var origin = Strings.FlowsScopeLoop(loop.Name);
            Add(loop.ForEach!.ItemVariable, origin, Strings.FlowsScopeLoopItem);
            Add(loop.ForEach.ItemVariable + "Index", origin, Strings.FlowsScopeLoopIndex);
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
            if (node.Kind == FlowNodeKind.SetVariable)
            {
                foreach (var assignment in node.Assignments)
                {
                    Add(assignment.Variable, Strings.FlowsScopeSetBy(node.Name), $"{FlowTexts.SourceName(assignment.Source)} {assignment.Name}".TrimEnd());
                }
            }
            else if (node.Kind == FlowNodeKind.Flow && flows.FirstOrDefault(f => f.Id == node.FlowId) is { } called)
            {
                foreach (var output in called.Outputs)
                {
                    // An empty mapping means "not copied"; no mapping means "same name" (FlowRunner.SubFlowAsync).
                    var target = node.Outputs.FirstOrDefault(o => o.Output == output.Name)?.Variable ?? output.Name;
                    Add(target, Strings.FlowsScopeOutputOf(node.Name), called.Name);
                }
            }
        }

        return all;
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
