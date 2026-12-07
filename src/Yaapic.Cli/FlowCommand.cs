using Yaapic.Composition;
using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Core.Storage;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;

namespace Yaapic.Cli;

/// <summary>The <c>flow</c> command: loads the workspace read-only, runs one flow and maps the result to an exit code (ADR 0022, ADR 0032).</summary>
internal static class FlowCommand
{
    private static readonly Dictionary<string, string> CodeTexts = new(StringComparer.Ordinal)
    {
        [FlowIssueCodes.NoStart] = "the flow has no start node",
        [FlowIssueCodes.SeveralStarts] = "the flow has several start nodes",
        [FlowIssueCodes.TooManyNodes] = "the flow has too many nodes",
        [FlowIssueCodes.TooManyEdges] = "the flow has too many edges",
        [FlowIssueCodes.EdgeUnknownNode] = "a link points to a node that does not exist",
        [FlowIssueCodes.EdgeUnknownPort] = "a link starts from a port the node does not have",
        [FlowIssueCodes.EdgeIntoStart] = "a link points into the start node",
        [FlowIssueCodes.DuplicateEdge] = "two links are identical",
        [FlowIssueCodes.RequestMissingId] = "no request is selected",
        [FlowIssueCodes.ScriptEmpty] = "the script is empty",
        [FlowIssueCodes.ForEachRange] = "the maximum number of items is out of range",
        [FlowIssueCodes.ForEachItemVariable] = "the item variable is missing",
        [FlowIssueCodes.ForEachSource] = "the items source is not valid",
        [FlowIssueCodes.DelayRange] = "the delay is out of range",
        [FlowIssueCodes.CheckSource] = "a check has an invalid source",
        [FlowIssueCodes.CheckOperator] = "a check has an invalid operator",
        [FlowIssueCodes.AssignmentVariable] = "an assignment has no variable name",
        [FlowIssueCodes.AssignmentSource] = "an assignment has an invalid source",
        [FlowIssueCodes.Unreachable] = "the node cannot be reached from the start",
        [FlowIssueCodes.ErrorPortOpen] = "the error port is not connected",
        [FlowIssueCodes.FailPortOpen] = "the fail port is not connected",
        [FlowIssueCodes.RequestNotFound] = "the request no longer exists",
        [FlowIssueCodes.SubFlowMissingId] = "no flow is selected",
        [FlowIssueCodes.InterfaceName] = "an input or output name is not valid",
        [FlowIssueCodes.FlowNotFound] = "the called flow no longer exists",
        [FlowIssueCodes.SubFlowCycle] = "the sub-flow calls this flow again (cycle)",
        [FlowIssueCodes.SubFlowInvalid] = "the called flow is not valid",
        [FlowIssueCodes.SubFlowInputMissing] = "a required input of the called flow is not set",
        [FlowIssueCodes.SubFlowInputUnknown] = "an input is not declared by the called flow",
        [FlowIssueCodes.SubFlowOutputUnknown] = "an output is not declared by the called flow",
    };

    /// <summary>Runs a flow.</summary>
    /// <param name="args">The parsed arguments.</param>
    /// <param name="stdout">Standard output.</param>
    /// <param name="stderr">Standard error.</param>
    /// <param name="environment">The process environment variables.</param>
    /// <param name="currentDirectory">Directory that relative report paths resolve against.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The process exit code.</returns>
    public static async Task<int> ExecuteAsync(
        FlowArguments args, TextWriter stdout, TextWriter stderr, IReadOnlyDictionary<string, string?> environment, string currentDirectory, CancellationToken ct)
    {
        var root = Path.GetFullPath(args.Workspace);
        if (!Directory.Exists(root))
        {
            return Fail(stderr, $"workspace '{root}' does not exist");
        }

        var overrides = VariableOverrides.FromEnvironment(environment);
        using var services = HeadlessComposition.Create(root, overrides);
        try
        {
            var tree = await services.Collections.LoadTreeAsync(ct);
            EnvironmentDefinition? env = null;
            if (args.Environment is { } name)
            {
                var matches = (await services.Environments.ListAsync(ct)).Where(e => string.Equals(e.Name, name, StringComparison.Ordinal)).ToList();
                if (matches.Count != 1)
                {
                    return Fail(stderr, matches.Count == 0 ? $"no environment named '{name}'" : $"{matches.Count} environments are named '{name}'");
                }

                env = matches[0];
            }

            var listing = await services.Flows.ListAsync(ct);
            foreach (var warning in listing.Warnings)
            {
                stderr.WriteLine($"warning: {warning}");
            }

            var found = FindFlows(listing.Flows, args.Flow);
            if (found.Count != 1)
            {
                return Fail(stderr, found.Count == 0 ? $"No flow named '{args.Flow}'." : $"Several flows are named '{args.Flow}'; use the id.");
            }

            var flow = found[0];
            var globals = await services.Globals.LoadAsync(ct);
            if (!CheckFlow(flow, listing.Flows, new TreeFlowRequestResolver(tree), stderr))
            {
                return (int)CliExitCode.Input;
            }

            WarnAboutEmptySecrets(stderr, env, tree, globals, overrides);
            stdout.WriteLine($"Running flow '{flow.Name}'");
            var result = await services.CreateFlowRunner(tree, env, globals).RunAsync(flow, new FlowRunOptions(PersistVariables: false, Flows: new ListFlowResolver(listing.Flows)), new ConsoleFlowProgress(stdout), ct);
            var summary = FlowRunSummary.From(result);
            stdout.WriteLine(
                $"{summary.Steps} steps, {summary.RequestsSent} requests, {summary.TestsPassed} tests passed, {summary.TestsFailed} failed, {summary.StepsInError} errors in {(long)summary.Duration.TotalMilliseconds} ms");
            if (result.Error is { } error)
            {
                stderr.WriteLine($"run error: {error}");
            }

            var reportCode = await WriteReportAsync(args, result, currentDirectory, stdout, stderr);
            return result.Status == RunStatus.Canceled ? (int)CliExitCode.Canceled
                : reportCode != 0 ? reportCode
                : summary.HasFailures ? (int)CliExitCode.Failures : (int)CliExitCode.Success;
        }
        catch (OperationCanceledException)
        {
            stderr.WriteLine("canceled");
            return (int)CliExitCode.Canceled;
        }
        catch (StorageException ex)
        {
            return Fail(stderr, ex.Message);
        }
    }

    // A GUID that equals an id picks that flow; anything else (or a GUID matching no id) is matched by name.
    private static List<FlowDefinition> FindFlows(IReadOnlyList<FlowDefinition> flows, string key)
    {
        if (Guid.TryParse(key, out var id) && flows.FirstOrDefault(f => f.Id == id) is { } byId)
        {
            return [byId];
        }

        return [.. flows.Where(f => string.Equals(f.Name, key, StringComparison.Ordinal))];
    }

    private static bool CheckFlow(FlowDefinition flow, IReadOnlyList<FlowDefinition> flows, IFlowRequestResolver resolver, TextWriter stderr)
    {
        var issues = FlowValidator.Validate(flow).Concat(FlowValidator.ValidateCalls(flow, flows)).ToList();
        issues.AddRange(MissingRequests(flow, resolver));
        Print(flow, issues, stderr, null);
        var byId = flows.GroupBy(f => f.Id).ToDictionary(g => g.Key, g => g.Last());
        var visited = new HashSet<Guid> { flow.Id };
        var pending = new Queue<FlowDefinition>([flow]);
        while (pending.TryDequeue(out var current))
        {
            foreach (var id in current.Nodes.Where(n => n.Kind == FlowNodeKind.Flow && n.FlowId is not null).Select(n => n.FlowId!.Value))
            {
                if (byId.TryGetValue(id, out var called) && visited.Add(id))
                {
                    Print(called, [.. MissingRequests(called, resolver)], stderr, called.Name);
                    pending.Enqueue(called);
                }
            }
        }

        return FlowValidator.CanRun(issues);
    }

    private static IEnumerable<FlowIssue> MissingRequests(FlowDefinition flow, IFlowRequestResolver resolver) =>
        flow.Nodes
            .Where(n => n.Kind == FlowNodeKind.Request && n.RequestId is { } id && id != Guid.Empty && resolver.Find(id) is null)
            .Select(n => new FlowIssue(FlowIssueSeverity.Warning, FlowIssueCodes.RequestNotFound, n.Id, null));

    private static void Print(FlowDefinition flow, IReadOnlyList<FlowIssue> issues, TextWriter stderr, string? prefix)
    {
        foreach (var issue in issues)
        {
            var node = issue.NodeId is { } id ? flow.FindNode(id)?.Name : null;
            var label = issue.Severity == FlowIssueSeverity.Error ? "error" : "warning";
            var where = prefix is null ? node ?? flow.Name : $"{prefix} > {node}";
            stderr.WriteLine($"{label}: {where}: {CodeTexts.GetValueOrDefault(issue.Code, issue.Code)}");
        }
    }

    private static async Task<int> WriteReportAsync(FlowArguments args, FlowRunResult result, string currentDirectory, TextWriter stdout, TextWriter stderr)
    {
        if (args.Reporter is not { } reporter)
        {
            return 0;
        }

        var json = reporter == CliReporter.Json;
        var path = args.Output is { } o
            ? Path.GetFullPath(o, currentDirectory)
            : Path.Combine(currentDirectory, json ? FlowReportJson.SuggestedFileName(result) : FlowReportJUnit.SuggestedFileName(result));
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
            }

            await File.WriteAllBytesAsync(path, json ? FlowReportJson.Write(result) : FlowReportJUnit.Write(result), CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine($"error: cannot write the report '{path}': {ex.Message}");
            return (int)CliExitCode.Input;
        }

        stdout.WriteLine($"Report ({(json ? "json" : "junit")}): {path}");
        return 0;
    }

    private static int Fail(TextWriter stderr, string message)
    {
        stderr.WriteLine($"error: {message}");
        return (int)CliExitCode.Input;
    }

    private static void WarnAboutEmptySecrets(
        TextWriter stderr, EnvironmentDefinition? env, IReadOnlyList<CollectionNode> tree, IReadOnlyList<KeyValueEntry> globals, IReadOnlyList<KeyValueEntry> overrides)
    {
        IEnumerable<KeyValueEntry> rows = [.. env?.Variables ?? [], .. tree.SelectMany(r => r.Folder?.Variables ?? []), .. globals];
        var overridden = overrides.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var name in VariableOverrides.FindEmptySecrets(rows).Where(n => !overridden.Contains(n)))
        {
            stderr.WriteLine($"warning: secret variable '{name}' has no value; set YAAPIC_VAR_{name} (yaapic-cli does not read the vault)");
        }
    }
}

/// <summary>Prints one line per flow step as the run goes; writes synchronously so lines keep their order.</summary>
/// <param name="stdout">Standard output.</param>
internal sealed class ConsoleFlowProgress(TextWriter stdout) : IProgress<FlowRunProgress>
{
    /// <summary>Prints the lines of one finished step.</summary>
    /// <param name="value">The notification.</param>
    public void Report(FlowRunProgress value)
    {
        if (value.Step is not { } s)
        {
            return;
        }

        var mark = s.Outcome switch
        {
            FlowStepOutcome.Passed => "PASS",
            FlowStepOutcome.Failed => "FAIL",
            FlowStepOutcome.Error => "ERROR",
            _ => "SKIP",
        };
        var kind = s.Kind.ToString();
        var indent = new string(' ', 2 * s.Depth);
        var line = s.Kind == FlowNodeKind.Flow
            ? $"{indent}  {mark,-5} {s.Index}. {s.NodeName} (flow: {s.CalledFlowName})"
            : $"{indent}  {mark,-5} {s.Index}. {s.NodeName} ({char.ToLowerInvariant(kind[0])}{kind[1..]})";
        if (s.Request?.StatusCode is { } code)
        {
            line += $" {code} {(long)s.Request.Duration.TotalMilliseconds} ms";
        }

        stdout.WriteLine(line);
        foreach (var t in s.Tests.Where(t => !t.Passed))
        {
            stdout.WriteLine($"{indent}        x {t.Name}{(string.IsNullOrEmpty(t.Message) ? "" : ": " + t.Message)}");
        }

        if (s.Error is { Length: > 0 } error)
        {
            stdout.WriteLine($"{indent}        ! {error}");
        }
    }
}
