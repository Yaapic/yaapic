using Yaapic.Composition;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Runner;
using Yaapic.Core.Storage;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Cli;

/// <summary>The <c>run</c> command: loads the workspace read-only, runs one folder and maps the result to an exit code (ADR 0022).</summary>
internal static class RunCommand
{
    private const int MaxIterations = 10000;

    /// <summary>Runs a folder.</summary>
    /// <param name="args">The parsed arguments.</param>
    /// <param name="stdout">Standard output.</param>
    /// <param name="stderr">Standard error.</param>
    /// <param name="environment">The process environment variables.</param>
    /// <param name="currentDirectory">Directory that relative report paths resolve against.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="userDataDirectory">Replaces the per-user data directory of user plugins and approvals (tests); <see langword="null"/> for the real one.</param>
    /// <returns>The process exit code.</returns>
    public static async Task<int> ExecuteAsync(
        RunArguments args, TextWriter stdout, TextWriter stderr, IReadOnlyDictionary<string, string?> environment, string currentDirectory, CancellationToken ct, string? userDataDirectory = null)
    {
        var root = Path.GetFullPath(args.Workspace);
        if (!Directory.Exists(root))
        {
            return Fail(stderr, $"workspace '{root}' does not exist");
        }

        var overrides = VariableOverrides.FromEnvironment(environment);
        using var services = HeadlessComposition.Create(root, overrides, userDataDirectory, (entry, origin) => WritePluginLine(stderr, entry, origin));
        try
        {
            if (!args.NoPlugins)
            {
                services.Plugins.TrustWorkspace = args.TrustWorkspacePlugins;
                await services.Plugins.ReloadAsync(ct);
            }

            var tree = await services.Collections.LoadTreeAsync(ct);
            var folder = RunPlanBuilder.FindFolder(tree, args.Folder);
            if (folder is null)
            {
                return Fail(stderr, $"no folder '{args.Folder}' in the workspace");
            }

            var items = RunPlanBuilder.ListRequests(folder);
            if (items.Count == 0)
            {
                return Fail(stderr, $"the folder '{args.Folder}' has no requests");
            }

            EnvironmentDefinition? env = null;
            if (args.Environment is { } name)
            {
                var matches = (await services.Environments.ListAsync(ct)).Where(e => string.Equals(e.Name, name, StringComparison.Ordinal)).ToList();
                if (matches.Count == 0)
                {
                    return Fail(stderr, $"no environment named '{name}'");
                }

                if (matches.Count > 1)
                {
                    return Fail(stderr, $"{matches.Count} environments are named '{name}'");
                }

                env = matches[0];
            }

            var globals = await services.Globals.LoadAsync(ct);
            IterationData? data = null;
            if (args.DataFile is { } path)
            {
                try
                {
                    var input = await services.Files.ReadFileAsync(path, ct);
                    data = IterationDataReader.Read(Path.GetFileName(path), input.Single.Text);
                }
                catch (Exception ex) when (ex is ImportException or IterationDataException)
                {
                    return Fail(stderr, $"data file '{path}': {ex.Message}");
                }
            }

            var iterations = args.Iterations ?? (data is { Rows.Count: > 0 } ? Math.Min(data.Rows.Count, MaxIterations) : 1);
            WarnAboutEmptySecrets(stderr, env, tree, folder, globals, overrides);
            if (!args.NoPlugins)
            {
                WarnAboutPlugins(stderr, services.Plugins, items);
            }

            var plan = new RunPlan(
                folder.Name, items, new RunOptions(iterations, args.DelayMs, args.StopOnFailure, PersistVariables: false), data?.Rows ?? []);
            stdout.WriteLine($"Running '{args.Folder}': {items.Count} requests x {iterations} iterations");
            var result = await services.CreateRunner(tree, env, globals).RunAsync(plan, new ConsoleRunProgress(stdout), ct);
            var code = Report(result, stdout, stderr);
            var reportCode = await WriteReportAsync(args, result, currentDirectory, stdout, stderr);
            return code == (int)CliExitCode.Canceled || reportCode == 0 ? code : reportCode;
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

    private static async Task<int> WriteReportAsync(RunArguments args, RunResult result, string currentDirectory, TextWriter stdout, TextWriter stderr)
    {
        if (args.Reporter is not { } reporter)
        {
            return 0;
        }

        var json = reporter == CliReporter.Json;
        var path = args.Output is { } o
            ? Path.GetFullPath(o, currentDirectory)
            : Path.Combine(currentDirectory, json ? RunReportJson.SuggestedFileName(result) : RunReportJUnit.SuggestedFileName(result));
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
            }

            await File.WriteAllBytesAsync(path, json ? RunReportJson.Write(result) : RunReportJUnit.Write(result), CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine($"error: cannot write the report '{path}': {ex.Message}");
            return (int)CliExitCode.Input;
        }

        stdout.WriteLine($"Report ({(json ? "json" : "junit")}): {path}");
        return 0;
    }

    private static void WritePluginLine(TextWriter stderr, ConsoleEntry entry, string origin)
    {
        if (entry.Level is ConsoleLevel.Warn or ConsoleLevel.Error)
        {
            stderr.WriteLine($"[{origin}] {entry.Message}");
        }
    }

    // Only the plugins that a request of this run signs with, and only when they cannot be used.
    private static void WarnAboutPlugins(TextWriter stderr, PluginCatalog plugins, IReadOnlyList<RunItem> items)
    {
        var ids = items.Select(i => i.Request.Auth).Where(a => a is { Kind: AuthKind.Plugin, Plugin: not null }).Select(a => a.Plugin!.PluginId).Distinct(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var entry = plugins.Find(id);
            if (entry is { State: PluginState.Enabled })
            {
                continue;
            }

            var state = entry is null ? "not installed" : entry.State.ToString();
            stderr.WriteLine($"warning: plugin '{id}' is not enabled ({state}{(entry?.Reason is { } r ? ": " + r : "")}); requests that use it will fail");
        }
    }

    private static int Fail(TextWriter stderr, string message)
    {
        stderr.WriteLine($"error: {message}");
        return (int)CliExitCode.Input;
    }

    private static void WarnAboutEmptySecrets(
        TextWriter stderr, EnvironmentDefinition? env, IReadOnlyList<Yaapic.Domain.Collections.CollectionNode> tree,
        Yaapic.Domain.Collections.CollectionNode folder, IReadOnlyList<KeyValueEntry> globals, IReadOnlyList<KeyValueEntry> overrides)
    {
        var top = tree.First(r => r.Id == folder.Id || r.Descendants().Any(d => d.Id == folder.Id));
        IEnumerable<KeyValueEntry> rows = [.. env?.Variables ?? [], .. top.Folder?.Variables ?? [], .. globals];
        var overridden = overrides.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var name in VariableOverrides.FindEmptySecrets(rows).Where(n => !overridden.Contains(n)))
        {
            stderr.WriteLine($"warning: secret variable '{name}' has no value; set YAAPIC_VAR_{name} (yaapic-cli does not read the vault)");
        }
    }

    private static int Report(RunResult result, TextWriter stdout, TextWriter stderr)
    {
        var s = RunSummary.From(result);
        var status = char.ToLowerInvariant(result.Status.ToString()[0]) + result.Status.ToString()[1..];
        stdout.WriteLine($"{status}: {s.Sent} sent, {s.Skipped} skipped, {s.Errors} errors, {s.FailedRequests} failed; tests {s.TestsPassed} passed, {s.TestsFailed} failed");
        if (result.Error is { } error)
        {
            stderr.WriteLine($"run error: {error}");
        }

        if (result.Status == RunStatus.Canceled)
        {
            return (int)CliExitCode.Canceled;
        }

        var bad = result.Status is RunStatus.StoppedOnFailure or RunStatus.Failed
            || result.Iterations.SelectMany(i => i.Requests).Any(r => r.Outcome is RunRequestOutcome.Failed or RunRequestOutcome.Error);
        return (int)(bad ? CliExitCode.Failures : CliExitCode.Success);
    }
}
