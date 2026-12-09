using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows;

/// <summary>What an import does with a flow whose id or name is already in the workspace.</summary>
public enum FlowCollision
{
    /// <summary>Import a copy with a new name (and a new id when the id is taken).</summary>
    Rename,

    /// <summary>Replace the existing flow, keeping its id so the flows that call it still do.</summary>
    Replace,

    /// <summary>Keep the existing flow; imported flows that call it call the existing one.</summary>
    Skip,
}

/// <summary>The kind of a remark made while planning an import.</summary>
public enum FlowImportNoteKind
{
    /// <summary>Imported under a new name; <c>Detail</c> is the new name.</summary>
    Renamed,

    /// <summary>Replaced an existing flow; <c>Detail</c> is the name of the replaced flow.</summary>
    Replaced,

    /// <summary>Not imported: a flow with that id or name exists.</summary>
    Skipped,

    /// <summary>Not imported: over the node or edge limit.</summary>
    Rejected,

    /// <summary>Not imported: an earlier flow of the file has the same id.</summary>
    Duplicate,

    /// <summary>A request node pointed to an unknown id and was matched by its path; <c>Detail</c> is the path.</summary>
    RequestRemapped,

    /// <summary>A request node points to a request that is not in the workspace; <c>Detail</c> is its path, or its id.</summary>
    RequestMissing,

    /// <summary>A sub-flow node calls a flow that is neither in the file nor in the workspace; <c>Detail</c> is its id.</summary>
    FlowMissing,

    /// <summary>The flow has validation errors; <c>Detail</c> is their count.</summary>
    Invalid,
}

/// <summary>A remark made while planning an import.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Flow">The name of the flow in the file.</param>
/// <param name="Detail">The detail described by <paramref name="Kind"/>.</param>
public sealed record FlowImportNote(FlowImportNoteKind Kind, string Flow, string Detail = "");

/// <summary>The flows to save for an import and the remarks to show.</summary>
/// <param name="Flows">The flows to save, references already re-mapped.</param>
/// <param name="Notes">The remarks, in file order.</param>
public sealed record FlowImportPlan(IReadOnlyList<FlowDefinition> Flows, IReadOnlyList<FlowImportNote> Notes);

/// <summary>Builds flow export bundles and plans their import (ADR 0031, "Export and import"). Pure.</summary>
public static class FlowTransfer
{
    /// <summary>The most flows a file may hold.</summary>
    public const int MaxFlows = 1000;

    /// <summary>Builds the bundle of some flows: they, then every flow they call (transitively), with the requests they point to.</summary>
    /// <param name="roots">The flows to export.</param>
    /// <param name="workspace">The workspace flows, where called flows are found; a root replaces the entry with its id.</param>
    /// <param name="requests">The workspace requests, which give the request paths.</param>
    /// <returns>The bundle; secret variable values are blanked.</returns>
    public static FlowBundle Export(IReadOnlyList<FlowDefinition> roots, IReadOnlyList<FlowDefinition> workspace, IFlowRequestResolver requests)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(requests);
        var byId = new Dictionary<Guid, FlowDefinition>();
        foreach (var flow in workspace.Concat(roots))
        {
            byId[flow.Id] = flow;
        }

        var flows = new List<FlowDefinition>();
        var seen = new HashSet<Guid>();
        var queue = new Queue<FlowDefinition>(roots);
        while (queue.TryDequeue(out var flow))
        {
            if (!seen.Add(flow.Id))
            {
                continue;
            }

            // Flow variables are plain text on disk, but a secret one must never leave with its value.
            flows.Add(flow with { Variables = [.. flow.Variables.Select(v => v.IsSecret ? v with { Value = "" } : v)] });
            foreach (var called in flow.Nodes.Select(n => n.FlowId).OfType<Guid>())
            {
                if (byId.TryGetValue(called, out var next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        var references = flows.SelectMany(f => f.Nodes).Select(n => n.RequestId).OfType<Guid>().Distinct()
            .Select(id => new FlowRequestReference(id, requests.Find(id) is { } item ? PathOf(item) : ""))
            .ToList();
        return new FlowBundle(flows, references);
    }

    /// <summary>Lists the flows of a bundle whose id or name (ignoring case) is already in the workspace.</summary>
    /// <param name="bundle">The bundle.</param>
    /// <param name="workspace">The workspace flows.</param>
    /// <returns>The names of the colliding flows of the bundle.</returns>
    public static IReadOnlyList<string> Collisions(FlowBundle bundle, IReadOnlyList<FlowDefinition> workspace)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(workspace);
        return [.. bundle.Flows.Where(f => Existing(f, workspace) is not null).Select(f => f.Name).Distinct()];
    }

    /// <summary>Plans the import of a bundle: collisions, re-mapped sub-flow and request references, validation remarks.</summary>
    /// <param name="bundle">The bundle read from the file.</param>
    /// <param name="workspace">The workspace flows.</param>
    /// <param name="requests">The workspace requests.</param>
    /// <param name="collision">What to do with a flow whose id or name exists.</param>
    /// <returns>The flows to save and the remarks.</returns>
    public static FlowImportPlan Plan(FlowBundle bundle, IReadOnlyList<FlowDefinition> workspace, IFlowRequestResolver requests, FlowCollision collision)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(requests);
        var planner = new Planner(bundle, workspace, requests, collision);
        // Every flow is placed (id and name chosen) before any reference is re-mapped, so a caller may come before the flow it calls.
        var kept = bundle.Flows.Select(planner.Place).OfType<(FlowDefinition Flow, string Source)>().ToList();
        return new FlowImportPlan([.. kept.Select(k => planner.Rewrite(k.Flow, k.Source))], [.. planner.Notes.Distinct()]);
    }

    // The state of one import: ids and names taken, the id each flow of the file ends up with, the remarks.
    private sealed class Planner(FlowBundle bundle, IReadOnlyList<FlowDefinition> workspace, IFlowRequestResolver requests, FlowCollision collision)
    {
        private readonly HashSet<Guid> _existingIds = [.. workspace.Select(f => f.Id)];
        private readonly HashSet<string> _names = new(workspace.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Guid> _replaced = [];
        private readonly Dictionary<Guid, Guid> _map = [];
        private readonly Dictionary<Guid, string> _hints = bundle.Requests.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First().Path);
        private readonly Dictionary<string, Guid> _byPath = requests.All.GroupBy(PathOf, StringComparer.Ordinal).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.First().Request.Id, StringComparer.Ordinal);

        public List<FlowImportNote> Notes { get; } = [];

        // Chooses the id and name of a flow of the file, or null when it is not imported.
        public (FlowDefinition Flow, string Source)? Place(FlowDefinition flow)
        {
            if (_map.ContainsKey(flow.Id))
            {
                Notes.Add(new(FlowImportNoteKind.Duplicate, flow.Name));
                return null;
            }

            if (flow.Nodes.Count > FlowLimits.MaxNodes || flow.Edges.Count > FlowLimits.MaxEdges)
            {
                Notes.Add(new(FlowImportNoteKind.Rejected, flow.Name));
                return null;
            }

            var target = Existing(flow, workspace);
            if (target is not null && collision == FlowCollision.Skip)
            {
                _map[flow.Id] = target.Id;
                Notes.Add(new(FlowImportNoteKind.Skipped, flow.Name));
                return null;
            }

            var id = flow.Id;
            if (target is not null && collision == FlowCollision.Replace && _replaced.Add(target.Id))
            {
                id = target.Id;
                _names.Remove(target.Name);
                Notes.Add(new(FlowImportNoteKind.Replaced, flow.Name, target.Name));
            }
            else if (_existingIds.Contains(id) || _map.ContainsValue(id))
            {
                id = Guid.NewGuid();
            }

            var name = UniqueName(flow.Name, _names);
            _names.Add(name);
            if (name != flow.Name)
            {
                Notes.Add(new(FlowImportNoteKind.Renamed, flow.Name, name));
            }

            _map[flow.Id] = id;
            return (flow with { Id = id, Name = name }, flow.Name);
        }

        // Re-maps the references of a placed flow and reports its validation errors.
        public FlowDefinition Rewrite(FlowDefinition flow, string source)
        {
            var result = flow with { Nodes = [.. flow.Nodes.Select(n => Remap(RemapFlow(n, source), source))] };
            var errors = FlowValidator.Validate(result).Count(i => i.Severity == FlowIssueSeverity.Error);
            if (errors > 0)
            {
                Notes.Add(new(FlowImportNoteKind.Invalid, source, errors.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }

            return result;
        }

        private FlowNode RemapFlow(FlowNode node, string source)
        {
            if (node.FlowId is not { } called)
            {
                return node;
            }

            if (_map.TryGetValue(called, out var to))
            {
                return node with { FlowId = to };
            }

            if (!_existingIds.Contains(called))
            {
                Notes.Add(new(FlowImportNoteKind.FlowMissing, source, called.ToString("D")));
            }

            return node;
        }

        private FlowNode Remap(FlowNode node, string source)
        {
            if (node.RequestId is not { } request || requests.Find(request) is not null)
            {
                return node;
            }

            var path = _hints.GetValueOrDefault(request, "");
            if (path.Length > 0 && _byPath.TryGetValue(path, out var match))
            {
                Notes.Add(new(FlowImportNoteKind.RequestRemapped, source, path));
                return node with { RequestId = match };
            }

            Notes.Add(new(FlowImportNoteKind.RequestMissing, source, path.Length > 0 ? path : request.ToString("D")));
            return node;
        }
    }

    // The flow of the workspace an imported flow collides with: same id first, then same name ignoring case.
    private static FlowDefinition? Existing(FlowDefinition flow, IReadOnlyList<FlowDefinition> workspace) =>
        workspace.FirstOrDefault(f => f.Id == flow.Id)
        ?? workspace.FirstOrDefault(f => string.Equals(f.Name, flow.Name, StringComparison.OrdinalIgnoreCase));

    private static string UniqueName(string name, HashSet<string> taken)
    {
        var candidate = name;
        for (var n = 2; taken.Contains(candidate); n++)
        {
            candidate = $"{name} {n}";
        }

        return candidate;
    }

    private static string PathOf(RunItem item) => item.Path.Length == 0 ? item.Request.Name : $"{item.Path}/{item.Request.Name}";
}
