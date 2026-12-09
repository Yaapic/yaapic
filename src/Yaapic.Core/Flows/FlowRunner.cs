using System.Text.Json;
using Yaapic.Core.Mocks;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Flows;

/// <summary>Runs a flow: depth-first traversal on an explicit stack from the start node (ADR 0032).</summary>
/// <param name="step">The step executor that sends request nodes, as the Runner does.</param>
/// <param name="scripts">The runner of <c>script</c> nodes.</param>
/// <param name="requests">Finds the saved requests of <c>request</c> nodes.</param>
/// <param name="time">The clock; times the steps and the delays.</param>
public sealed class FlowRunner(RunStepExecutor step, FlowScriptRunner scripts, IFlowRequestResolver requests, TimeProvider time)
{
    private readonly RunStepExecutor _step = step;
    private readonly FlowScriptRunner _scripts = scripts;
    private readonly IFlowRequestResolver _requests = requests;
    private readonly TimeProvider _time = time;

    /// <summary>Runs a flow until an <c>end</c> node, an empty stack, an unrouted error, the step guard or a cancellation.</summary>
    /// <param name="flow">The flow.</param>
    /// <param name="options">The run options.</param>
    /// <param name="progress">Receives a notification when a node starts and when its step ends; may be <see langword="null"/>.</param>
    /// <param name="ct">The cancellation token; cancelling it ends the run as <see cref="RunStatus.Canceled"/>, never throws.</param>
    /// <returns>The result, with every step done before the run ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="flow"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">The flow has a validation error; the message is the first error code.</exception>
    public async Task<FlowRunResult> RunAsync(FlowDefinition flow, FlowRunOptions options, IProgress<FlowRunProgress>? progress, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(options);
        IReadOnlyList<FlowDefinition> flows = (options.Flows as ListFlowResolver)?.Flows ?? [];
        if (FlowValidator.Validate(flow).Concat(FlowValidator.ValidateCalls(flow, flows)).FirstOrDefault(i => i.Severity == FlowIssueSeverity.Error) is { } issue)
        {
            throw new ArgumentException(issue.Code, nameof(flow));
        }

        DateTimeOffset startedAt = _time.GetUtcNow();
        long started = _time.GetTimestamp();
        var context = new RunContext(this, options, progress, ct);
        var run = new Run(context, flow, [.. flow.Variables.Where(v => v.Enabled)], 0, null);
        RunStatus status;
        string? error;
        try
        {
            (status, error, _) = await run.LoopAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            (status, error) = (RunStatus.Canceled, null);
        }

        return new FlowRunResult(flow.Id, flow.Name, startedAt, _time.GetElapsedTime(started), status, error, context.Steps, [.. run.Variables.Select(v => v.Key)])
        {
            Variables = options.KeepDetails
                ? [.. run.Variables.Select(v => new FlowVariableValue(v.Key, _scripts.Redact(v.Value), v.IsSecret, run.SetBy.GetValueOrDefault(v.Key)))]
                : [],
        };
    }

    private abstract record Work;

    private sealed record Visit(FlowNode Node, FlowPayload Input) : Work;

    private sealed record ForEachFrame(FlowNode Node, FlowPayload Input, IReadOnlyList<JsonElement> Items, int Next) : Work;

    // What a node did: the step fields and the payload emitted on Port.
    private sealed record NodeOutcome(
        FlowStepOutcome Outcome,
        string? Port,
        FlowPayload Output,
        IReadOnlyList<TestResult>? Tests = null,
        IReadOnlyList<ConsoleEntry>? Console = null,
        string? Error = null,
        RunRequestResult? Request = null,
        IReadOnlyList<JsonElement>? Items = null,
        Guid? CalledFlowId = null,
        string? CalledFlowName = null,
        HttpResponseData? Response = null);

    // How a traversal ended; EndInput is the input payload of the end node that ended it, if any.
    private readonly record struct RunEnd(RunStatus Status, string? Error, FlowPayload? EndInput);

    // What every traversal of one run shares, the root flow and its sub-flows alike.
    private sealed class RunContext(FlowRunner owner, FlowRunOptions options, IProgress<FlowRunProgress>? progress, CancellationToken ct)
    {
        private long _keptBytes;

        public FlowRunner Owner { get; } = owner;

        public FlowRunOptions Options { get; } = options;

        public IProgress<FlowRunProgress>? Progress { get; } = progress;

        public CancellationToken Ct { get; } = ct;

        public RunVariableState State { get; } = new();

        // The steps sorted by index; a flow step is inserted before the nested steps that finished first.
        public List<FlowStepResult> Steps { get; } = [];

        // The number of steps started so far: the next step index.
        public int Started { get; set; }

        // Set when the step guard stops the run, so every enclosing traversal ends with it.
        public RunEnd? Halt { get; set; }

        public void Add(FlowStepResult step) => Steps.Insert(Steps.FindLastIndex(s => s.Index < step.Index) + 1, step);

        // The response a step keeps for the app: cut per step, none once the run budget is used (ADR 0032 amendment).
        public (HttpResponseData? Response, bool Truncated) Keep(HttpResponseData? response)
        {
            if (!Options.KeepDetails || response is null)
            {
                return (null, false);
            }

            int length = Math.Min(response.Body.Length, FlowLimits.MaxKeptResponseBytes);
            if (_keptBytes + length > FlowLimits.MaxKeptResponseBytesPerRun)
            {
                return (null, false);
            }

            _keptBytes += length;
            return length == response.Body.Length ? (response, false) : (response with { Body = response.Body[..length] }, true);
        }
    }

    private sealed class Run(RunContext context, FlowDefinition flow, List<KeyValueEntry> variables, int depth, int? parentIndex)
    {
        private readonly Stack<Work> _stack = new();
        private readonly FlowRunner _owner = context.Owner;
        private readonly FlowRunOptions _options = context.Options;
        private readonly CancellationToken _ct = context.Ct;
        private readonly RunVariableState _state = context.State;

        public List<KeyValueEntry> Variables { get; } = variables;

        // The name of the node that set each variable last; initial values have no entry.
        public Dictionary<string, string> SetBy { get; } = [];

        public async Task<RunEnd> LoopAsync()
        {
            _stack.Push(new Visit(flow.Nodes.Single(n => n.Kind == FlowNodeKind.Start), FlowPayload.Empty));
            while (_stack.TryPop(out Work? work))
            {
                if (_ct.IsCancellationRequested)
                {
                    return new(RunStatus.Canceled, null, null);
                }

                if (work is ForEachFrame frame)
                {
                    NextItem(frame);
                    continue;
                }

                var (node, input) = (Visit)work;
                if (context.Started >= FlowLimits.MaxSteps)
                {
                    context.Halt = new RunEnd(RunStatus.Failed, Strings.FlowStepGuard, null);
                    return context.Halt.Value;
                }

                int index = context.Started++;
                context.Progress?.Report(new FlowRunProgress(null, node.Id, context.Steps.Count, depth));
                long started = _owner._time.GetTimestamp();
                NodeOutcome? done = await ExecuteNodeAsync(node, input, index).ConfigureAwait(false);
                if (done is null || _ct.IsCancellationRequested)
                {
                    return context.Halt ?? new(RunStatus.Canceled, null, null);
                }

                bool unrouted = done.Outcome == FlowStepOutcome.Error && !Targets(node, FlowPorts.Error).Any();
                var (response, truncated) = context.Keep(done.Response);
                var result = new FlowStepResult(
                    index, node.Id, node.Name, node.Kind, done.Outcome, unrouted ? null : done.Port, _owner._time.GetElapsedTime(started),
                    done.Request, done.Tests ?? [], done.Console ?? [], done.Error)
                {
                    ParentIndex = parentIndex,
                    Depth = depth,
                    CalledFlowId = done.CalledFlowId,
                    CalledFlowName = done.CalledFlowName,
                    Response = response,
                    IsResponseTruncated = truncated,
                };
                context.Add(result);
                context.Progress?.Report(new FlowRunProgress(result, null, context.Steps.Count, depth));
                if (unrouted)
                {
                    return new(RunStatus.Failed, Strings.FlowNodeFailed(node.Name, done.Error), null);
                }

                if (node.Kind == FlowNodeKind.End)
                {
                    return new(RunStatus.Completed, null, input);
                }

                if (done.Items is { } items)
                {
                    _stack.Push(new ForEachFrame(node, input, items, 0));
                }
                else if (done.Port is { } port)
                {
                    PushTargets(node, port, done.Output);
                }
            }

            return new(RunStatus.Completed, null, null);
        }

        private void NextItem(ForEachFrame frame)
        {
            if (frame.Next >= frame.Items.Count)
            {
                PushTargets(frame.Node, FlowPorts.Done, frame.Input);
                return;
            }

            JsonElement item = frame.Items[frame.Next];
            string name = FlowVariableNames.Normalize(frame.Node.ForEach!.ItemVariable);
            Set(name, MockBodyPathResolver.ToConditionText(item), frame.Node);
            Set(name + "Index", frame.Next.ToString(System.Globalization.CultureInfo.InvariantCulture), frame.Node);
            _stack.Push(frame with { Next = frame.Next + 1 });
            PushTargets(frame.Node, FlowPorts.Item, FlowPayload.FromItem(item, frame.Input));
        }

        // Null when the node was canceled or the step guard stopped the run.
        private async Task<NodeOutcome?> ExecuteNodeAsync(FlowNode node, FlowPayload input, int index)
        {
            switch (node.Kind)
            {
                case FlowNodeKind.Flow:
                    return await SubFlowAsync(node, input, index).ConfigureAwait(false);
                case FlowNodeKind.Start:
                    return new(FlowStepOutcome.Passed, FlowPorts.Out, FlowPayload.Empty);
                case FlowNodeKind.End:
                    return new(FlowStepOutcome.Passed, null, input);
                case FlowNodeKind.Request:
                    return await RequestAsync(node).ConfigureAwait(false);
                case FlowNodeKind.Script:
                    return await ScriptAsync(node, input).ConfigureAwait(false);
                case FlowNodeKind.Condition:
                    bool holds = FlowValueReader.Matches(node.Match, node.Checks, input, Source(input));
                    return new(FlowStepOutcome.Passed, holds ? FlowPorts.True : FlowPorts.False, input);
                case FlowNodeKind.Assert:
                    return AssertChecks(node, input);
                case FlowNodeKind.SetVariable:
                    return SetVariables(node, input);
                case FlowNodeKind.Delay:
                    await Task.Delay(TimeSpan.FromMilliseconds(node.DelayMs), _owner._time, _ct).ConfigureAwait(false);
                    return new(FlowStepOutcome.Passed, FlowPorts.Out, input);
                default:
                    return ForEach(node, input);
            }
        }

        // ADR 0037 "Execution": a nested traversal with its own flow variables, inputs in, outputs out.
        private async Task<NodeOutcome?> SubFlowAsync(FlowNode node, FlowPayload input, int index)
        {
            FlowDefinition? child = node.FlowId is { } id ? _options.Flows?.Find(id) : null;
            NodeOutcome Fail(string error) =>
                new(FlowStepOutcome.Error, FlowPorts.Error, input with { Error = error }, Error: error, CalledFlowId: node.FlowId, CalledFlowName: child?.Name);

            if (depth + 1 > FlowLimits.MaxSubFlowDepth)
            {
                return Fail(Strings.FlowSubFlowDepth);
            }

            if (child is null)
            {
                return Fail(Strings.FlowSubFlowMissing(node.Name));
            }

            if (!FlowValidator.CanRun(FlowValidator.Validate(child)))
            {
                return Fail(Strings.FlowSubFlowInvalid(child.Name));
            }

            List<ConsoleEntry> console = [];
            var run = new Run(context, child, [.. child.Variables.Where(v => v.Enabled)], depth + 1, index);
            IVariableSource source = Source(input);
            foreach (FlowInput declared in child.Inputs)
            {
                IReadOnlyList<string> values = node.Inputs.FirstOrDefault(a => a.Variable == declared.Name) is { } row
                    ? FlowValueReader.Read(row.Source, row.Name, input, source)
                    : [];
                if ((values.Count > 0 ? values[0] : declared.Default) is { } value)
                {
                    run.Set(declared.Name, value, node);
                }
                else
                {
                    console.Add(Warn(Strings.FlowInputNoValue(declared.Name, child.Name)));
                }
            }

            RunEnd end = await run.LoopAsync().ConfigureAwait(false);
            if (end.Status == RunStatus.Canceled || context.Halt is not null)
            {
                return null;
            }

            if (end.Status == RunStatus.Failed)
            {
                return Fail(end.Error!) with { Console = console };
            }

            foreach (FlowOutput declared in child.Outputs)
            {
                FlowOutputMapping? row = node.Outputs.FirstOrDefault(o => o.Output == declared.Name);
                if (row is { Variable: "" })
                {
                    continue;
                }

                if (run.Variables.FirstOrDefault(v => v.Key == declared.Name) is { } set)
                {
                    Set(row?.Variable ?? declared.Name, set.Value, node);
                }
                else
                {
                    console.Add(Warn(Strings.FlowOutputNotSet(declared.Name, child.Name)));
                }
            }

            bool failed = context.Steps.Any(s => s.Index > index && s.Outcome is FlowStepOutcome.Failed or FlowStepOutcome.Error);
            return new(failed ? FlowStepOutcome.Failed : FlowStepOutcome.Passed, FlowPorts.Out, end.EndInput ?? input,
                Console: console, CalledFlowId: child.Id, CalledFlowName: child.Name);
        }

        private ConsoleEntry Warn(string message) => new(_owner._time.GetUtcNow(), ConsoleLevel.Warn, ConsoleSource.System, message);

        private async Task<NodeOutcome?> RequestAsync(FlowNode node)
        {
            Guid? id = node.RequestId;
            if ((id is { } requestId ? _owner._requests.Find(requestId) : null) is not { } item)
            {
                string missing = Strings.FlowRequestMissing(node.Name);
                return new(FlowStepOutcome.Error, FlowPorts.Error, new FlowPayload(null, [], null, id, missing), Error: missing);
            }

            RunStepResult executed = await _owner._step.ExecuteAsync(
                item, _state, new ScriptRunContext(0, 1, [.. Variables], InRunner: false), _options.PersistVariables, _options.Limits, _ct).ConfigureAwait(false);
            if (executed.IsCanceled)
            {
                return null;
            }

            SetAll(executed.Report.Locals, node);
            RunRequestResult result = executed.Result;
            FlowStepOutcome outcome = FlowStepOutcomes.From(result.Outcome);
            Guid sent = item.Request.Id;
            FlowPayload output;
            if (outcome == FlowStepOutcome.Error)
            {
                output = new FlowPayload(null, [], null, sent, result.Error);
            }
            else
            {
                HttpResponseData? response = executed.Report.Report?.Result.Response;
                output = response is null
                    ? new FlowPayload(null, [], null, sent, null)
                    : new FlowPayload(response.StatusCode, response.Headers, ScriptResponse.FromData(response).BodyText, sent, null);
            }

            return new(outcome, outcome == FlowStepOutcome.Error ? FlowPorts.Error : FlowPorts.Out, output, result.Tests, result.Console, result.Error, result,
                Response: executed.Report.Report?.Result.Response);
        }

        private async Task<NodeOutcome?> ScriptAsync(FlowNode node, FlowPayload input)
        {
            FlowScriptOutcome run = await _owner._scripts.RunAsync(node, input, _state, [.. Variables], _options.PersistVariables, _options.Limits, _ct).ConfigureAwait(false);
            if (run.Run.Status == ScriptRunStatus.Canceled)
            {
                return null;
            }

            SetAll(run.Locals, node);
            return run.Error is null
                ? new(FlowStepOutcomes.FromTests(run.Tests), FlowPorts.Out, input, run.Tests, run.Console)
                : new(FlowStepOutcome.Error, FlowPorts.Error, input with { Error = run.Error }, run.Tests, run.Console, run.Error);
        }

        private NodeOutcome AssertChecks(FlowNode node, FlowPayload input)
        {
            IVariableSource source = Source(input);
            string origin = Strings.ScriptOriginFlow(node.Name);
            List<TestResult> tests = [];
            foreach (FlowCheck check in node.Checks.Where(c => c.Enabled))
            {
                bool passed = FlowValueReader.IsMet(check, input, source, out string actual);
                tests.Add(new TestResult(
                    FlowValueReader.CheckLabel(check), passed, passed ? null : Strings.FlowAssertFailed(check.Operator, check.Value, actual), TimeSpan.Zero, origin));
            }

            FlowStepOutcome outcome = FlowStepOutcomes.FromTests(tests);
            return new(outcome, outcome == FlowStepOutcome.Passed ? FlowPorts.Pass : FlowPorts.Fail, input, tests);
        }

        private NodeOutcome SetVariables(FlowNode node, FlowPayload input)
        {
            List<ConsoleEntry> console = [];
            foreach (FlowAssignment assignment in node.Assignments)
            {
                // The source is rebuilt so an assignment sees the ones before it.
                IReadOnlyList<string> values = FlowValueReader.Read(assignment.Source, assignment.Name, input, Source(input));
                if (values.Count > 0)
                {
                    Set(assignment.Variable, values[0], node);
                }
                else
                {
                    string name = FlowVariableNames.Normalize(assignment.Variable);
                    Variables.RemoveAll(v => v.Key == name);
                    console.Add(new ConsoleEntry(_owner._time.GetUtcNow(), ConsoleLevel.Warn, ConsoleSource.System, Strings.FlowVariableCleared(name)));
                }
            }

            return new(FlowStepOutcome.Passed, FlowPorts.Out, input, Console: console);
        }

        private NodeOutcome ForEach(FlowNode node, FlowPayload input)
        {
            if (!FlowValueReader.TryListItems(node.ForEach!, input, Source(input), out IReadOnlyList<JsonElement> items))
            {
                return new(FlowStepOutcome.Error, FlowPorts.Error, input, Error: Strings.FlowForEachNotArray);
            }

            return new(FlowStepOutcome.Passed, items.Count > 0 ? FlowPorts.Item : FlowPorts.Done, input, Items: items);
        }

        private IVariableSource Source(FlowPayload input) => _owner._scripts.Scopes(input.RequestId, _state, Variables).CreateSource();

        private IEnumerable<FlowEdge> Targets(FlowNode node, string port) => flow.Edges.Where(e => e.From == node.Id && e.Port == port);

        private void PushTargets(FlowNode node, string port, FlowPayload payload)
        {
            foreach (FlowEdge edge in Targets(node, port).Reverse())
            {
                _stack.Push(new Visit(flow.FindNode(edge.To)!, payload));
            }
        }

        private void SetAll(IReadOnlyList<KeyValueEntry> entries, FlowNode by)
        {
            foreach (KeyValueEntry entry in entries)
            {
                Set(entry.Key, entry.Value, by);
            }
        }

        // Names typed as " token " or "{{token}}" are stored as "token", the name a {{token}} reference looks up.
        private void Set(string name, string value, FlowNode by)
        {
            name = FlowVariableNames.Normalize(name);
            SetBy[name] = by.Name;
            int index = Variables.FindIndex(v => v.Key == name);
            if (index >= 0)
            {
                Variables[index] = Variables[index] with { Value = value };
            }
            else
            {
                Variables.Add(new KeyValueEntry(name, value));
            }
        }
    }
}
