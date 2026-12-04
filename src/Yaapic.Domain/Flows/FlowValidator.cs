namespace Yaapic.Domain.Flows;

/// <summary>Checks that a flow can run (ADR 0031, "Validation").</summary>
public static class FlowValidator
{
    /// <summary>Lists the issues of a flow, errors first, then by node order.</summary>
    /// <param name="flow">The flow.</param>
    /// <returns>The issues.</returns>
    public static IReadOnlyList<FlowIssue> Validate(FlowDefinition flow)
    {
        var issues = new List<FlowIssue>();
        var nodes = flow.Nodes;
        var starts = nodes.Where(n => n.Kind == FlowNodeKind.Start).ToList();
        if (starts.Count == 0)
        {
            issues.Add(Error(FlowIssueCodes.NoStart));
        }
        else if (starts.Count > 1)
        {
            issues.Add(Error(FlowIssueCodes.SeveralStarts));
        }

        if (nodes.Count > FlowLimits.MaxNodes)
        {
            issues.Add(Error(FlowIssueCodes.TooManyNodes));
        }

        if (flow.Edges.Count > FlowLimits.MaxEdges)
        {
            issues.Add(Error(FlowIssueCodes.TooManyEdges));
        }

        var seen = new HashSet<(Guid, string, Guid)>();
        foreach (var e in flow.Edges)
        {
            var code = EdgeCode(flow, e.From, e.Port, e.To);
            if (code is null && !seen.Add((e.From, e.Port, e.To)))
            {
                code = FlowIssueCodes.DuplicateEdge;
            }

            if (code is not null)
            {
                issues.Add(Error(code, null, e.Id));
            }
        }

        CheckInterface(flow.Inputs.Select(i => i.Name), issues);
        CheckInterface(flow.Outputs.Select(o => o.Name), issues);

        foreach (var n in nodes)
        {
            CheckNode(flow, n, issues);
        }

        if (starts.Count == 1)
        {
            var reached = Reachable(flow, starts[0].Id);
            issues.AddRange(nodes.Where(n => !reached.Contains(n.Id)).Select(n => Warning(FlowIssueCodes.Unreachable, n.Id)));
        }

        // Stable sort: errors first, the order of discovery (global, edges, nodes) is kept inside each group.
        return [.. issues.OrderBy(i => i.Severity)];
    }

    /// <summary>Checks the sub-flow nodes of a flow against the other flows of the workspace (ADR 0037, "Validation").</summary>
    /// <param name="flow">The flow to check.</param>
    /// <param name="flows">The workspace flows; the entry with the id of <paramref name="flow"/> is replaced by <paramref name="flow"/>.</param>
    /// <returns>The issues, errors first, then by node order; each carries the calling node.</returns>
    public static IReadOnlyList<FlowIssue> ValidateCalls(FlowDefinition flow, IReadOnlyList<FlowDefinition> flows)
    {
        var byId = new Dictionary<Guid, FlowDefinition>();
        foreach (var f in flows)
        {
            byId[f.Id] = f;
        }

        byId[flow.Id] = flow;
        var issues = new List<FlowIssue>();
        foreach (var n in flow.Nodes.Where(n => n.Kind == FlowNodeKind.Flow && n.FlowId is not null))
        {
            if (!byId.TryGetValue(n.FlowId!.Value, out var called))
            {
                issues.Add(Error(FlowIssueCodes.FlowNotFound, n.Id));
                continue;
            }

            if (CallsReach(called, flow.Id, byId, []))
            {
                issues.Add(Error(FlowIssueCodes.SubFlowCycle, n.Id));
            }

            if (!CanRun(Validate(called)))
            {
                issues.Add(Error(FlowIssueCodes.SubFlowInvalid, n.Id));
            }

            issues.AddRange(called.Inputs.Where(i => i.IsRequired && !n.Inputs.Any(a => a.Variable == i.Name))
                .Select(_ => Error(FlowIssueCodes.SubFlowInputMissing, n.Id)));
            issues.AddRange(n.Inputs.Where(a => !called.Inputs.Any(i => i.Name == a.Variable))
                .Select(_ => Warning(FlowIssueCodes.SubFlowInputUnknown, n.Id)));
            issues.AddRange(n.Outputs.Where(o => !called.Outputs.Any(x => x.Name == o.Output))
                .Select(_ => Warning(FlowIssueCodes.SubFlowOutputUnknown, n.Id)));
        }

        return [.. issues.OrderBy(i => i.Severity)];
    }

    // Depth-first over the call graph; the visited set ends a cycle that does not involve the target.
    private static bool CallsReach(FlowDefinition from, Guid target, Dictionary<Guid, FlowDefinition> byId, HashSet<Guid> visited)
    {
        if (from.Id == target)
        {
            return true;
        }

        if (!visited.Add(from.Id))
        {
            return false;
        }

        return from.Nodes.Where(n => n.Kind == FlowNodeKind.Flow && n.FlowId is not null)
            .Any(n => byId.TryGetValue(n.FlowId!.Value, out var next) && CallsReach(next, target, byId, visited));
    }

    /// <summary>Tells whether a flow has no error.</summary>
    /// <param name="issues">The issues returned by <see cref="Validate"/>.</param>
    /// <returns><see langword="true"/> when no issue is an error.</returns>
    public static bool CanRun(IReadOnlyList<FlowIssue> issues) => issues.All(i => i.Severity != FlowIssueSeverity.Error);

    /// <summary>Tells whether a new edge would be valid.</summary>
    /// <param name="flow">The flow.</param>
    /// <param name="from">The source node.</param>
    /// <param name="port">The output port of the source.</param>
    /// <param name="to">The target node.</param>
    /// <returns><see langword="true"/> when the edge follows the rules of <see cref="Validate"/> (self-loops are allowed).</returns>
    public static bool CanConnect(FlowDefinition flow, Guid from, string port, Guid to) =>
        EdgeCode(flow, from, port, to) is null && !flow.Edges.Any(e => e.From == from && e.Port == port && e.To == to);

    private static string? EdgeCode(FlowDefinition flow, Guid from, string port, Guid to)
    {
        var source = flow.FindNode(from);
        var target = flow.FindNode(to);
        if (source is null || target is null)
        {
            return FlowIssueCodes.EdgeUnknownNode;
        }

        if (!FlowPorts.OutputsOf(source.Kind).Contains(port))
        {
            return FlowIssueCodes.EdgeUnknownPort;
        }

        return FlowPorts.HasInput(target.Kind) ? null : FlowIssueCodes.EdgeIntoStart;
    }

    private static void CheckNode(FlowDefinition flow, FlowNode n, List<FlowIssue> issues)
    {
        void Err(string code) => issues.Add(Error(code, n.Id));
        switch (n.Kind)
        {
            case FlowNodeKind.Request:
                if (n.RequestId is null || n.RequestId == Guid.Empty)
                {
                    Err(FlowIssueCodes.RequestMissingId);
                }

                break;
            case FlowNodeKind.Script:
                if (n.Script is null || n.Script.IsEmpty)
                {
                    Err(FlowIssueCodes.ScriptEmpty);
                }

                break;
            case FlowNodeKind.ForEach:
                var f = n.ForEach;
                if (f is null || f.MaxItems is < 1 or > FlowLimits.MaxForEachItems)
                {
                    Err(FlowIssueCodes.ForEachRange);
                }

                if (f is null || string.IsNullOrWhiteSpace(f.ItemVariable))
                {
                    Err(FlowIssueCodes.ForEachItemVariable);
                }

                if (f is null || !FlowValueSources.All.Contains(f.Source))
                {
                    Err(FlowIssueCodes.ForEachSource);
                }

                break;
            case FlowNodeKind.Delay:
                if (n.DelayMs is < 0 or > FlowLimits.MaxDelayMs)
                {
                    Err(FlowIssueCodes.DelayRange);
                }

                break;
            case FlowNodeKind.Condition or FlowNodeKind.Assert:
                foreach (var c in n.Checks.Where(c => c.Enabled))
                {
                    if (!FlowValueSources.All.Contains(c.Source))
                    {
                        Err(FlowIssueCodes.CheckSource);
                    }

                    if (!FlowOperators.All.Contains(c.Operator))
                    {
                        Err(FlowIssueCodes.CheckOperator);
                    }
                }

                break;
            case FlowNodeKind.SetVariable:
                CheckAssignments(n.Assignments, Err);
                break;
            case FlowNodeKind.Flow:
                if (n.FlowId is null || n.FlowId == Guid.Empty)
                {
                    Err(FlowIssueCodes.SubFlowMissingId);
                }

                CheckAssignments(n.Inputs, Err);
                break;
        }

        if (n.Kind is FlowNodeKind.Request or FlowNodeKind.Script or FlowNodeKind.Flow && !HasEdge(flow, n.Id, FlowPorts.Error))
        {
            issues.Add(Warning(FlowIssueCodes.ErrorPortOpen, n.Id));
        }

        if (n.Kind == FlowNodeKind.Assert && !HasEdge(flow, n.Id, FlowPorts.Fail))
        {
            issues.Add(Warning(FlowIssueCodes.FailPortOpen, n.Id));
        }
    }

    private static void CheckAssignments(IReadOnlyList<FlowAssignment> rows, Action<string> err)
    {
        foreach (var a in rows)
        {
            if (string.IsNullOrWhiteSpace(a.Variable))
            {
                err(FlowIssueCodes.AssignmentVariable);
            }

            if (!FlowValueSources.All.Contains(a.Source))
            {
                err(FlowIssueCodes.AssignmentSource);
            }
        }
    }

    private static void CheckInterface(IEnumerable<string> names, List<FlowIssue> issues)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || !seen.Add(name))
            {
                issues.Add(Error(FlowIssueCodes.InterfaceName));
            }
        }
    }

    private static bool HasEdge(FlowDefinition flow, Guid from, string port) => flow.Edges.Any(e => e.From == from && e.Port == port);

    private static HashSet<Guid> Reachable(FlowDefinition flow, Guid start)
    {
        var reached = new HashSet<Guid> { start };
        var queue = new Queue<Guid>([start]);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            foreach (var e in flow.Edges.Where(e => e.From == id && reached.Add(e.To)))
            {
                queue.Enqueue(e.To);
            }
        }

        return reached;
    }

    private static FlowIssue Error(string code, Guid? node = null, Guid? edge = null) => new(FlowIssueSeverity.Error, code, node, edge);

    private static FlowIssue Warning(string code, Guid node) => new(FlowIssueSeverity.Warning, code, node, null);
}
