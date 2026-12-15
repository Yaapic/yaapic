using System.Globalization;

namespace Yaapic.Cli;

/// <summary>Hand-written parser of the <c>yaapic-cli</c> command line.</summary>
internal static class CliArgumentParser
{
    private static readonly HashSet<string> ValueOptions =
        ["--flow", "--folder", "--environment", "--iterations", "--data", "--delay", "--reporter", "--output"];

    /// <summary>Parses the arguments.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The parse result; <see cref="CliCommandKind.Error"/> carries the message.</returns>
    public static CliParseResult Parse(IReadOnlyList<string> args)
    {
        if (args.Any(a => a is "--help" or "-h"))
            return new(CliCommandKind.Help, null, null);
        if (args.Contains("--version"))
            return new(CliCommandKind.Version, null, null);
        if (args.Count == 0)
            return Fail("missing command (expected 'run', 'flow', 'plugin' or 'ai')");
        if (args[0] == "plugin")
            return ParsePlugin(args);
        if (args[0] == "ai")
            return ParseAi(args);
        var isFlow = args[0] == "flow";
        if (args[0] != "run" && !isFlow)
            return Fail($"unknown command '{args[0]}'");

        string? workspace = null;
        var values = new Dictionary<string, string>();
        var stopOnFailure = false;
        var flags = new HashSet<string>();
        for (var i = 1; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                if (workspace is not null)
                    return Fail($"unexpected argument '{arg}'");
                workspace = arg;
                continue;
            }

            var eq = arg.IndexOf('=');
            var name = eq < 0 ? arg : arg[..eq];
            if (isFlow && name is "--folder" or "--iterations" or "--data" or "--delay" or "--stop-on-failure" or "--no-plugins" or "--trust-workspace-plugins")
                return Fail($"Option '{name}' is not valid for the flow command.");
            if (!isFlow && name == "--flow")
                return Fail($"unknown option '{name}'");
            if (name is "--no-plugins" or "--trust-workspace-plugins")
            {
                if (eq >= 0)
                    return Fail($"option '{name}' takes no value");
                if (!flags.Add(name))
                    return Fail($"option '{name}' is given twice");
                continue;
            }

            if (name == "--stop-on-failure")
            {
                if (eq >= 0)
                    return Fail($"option '{name}' takes no value");
                if (stopOnFailure)
                    return Fail($"option '{name}' is given twice");
                stopOnFailure = true;
                continue;
            }

            if (!ValueOptions.Contains(name))
                return Fail($"unknown option '{name}'");
            string value;
            if (eq >= 0)
                value = arg[(eq + 1)..];
            else if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                value = args[++i];
            else
                return Fail($"option '{name}' needs a value");
            if (!values.TryAdd(name, value))
                return Fail($"option '{name}' is given twice");
        }

        if (workspace is null)
            return Fail("missing <workspace>");
        if (flags.Count == 2)
            return Fail("--no-plugins and --trust-workspace-plugins cannot be used together");
        if (isFlow)
            return ParseFlow(workspace, values);
        if (!values.TryGetValue("--folder", out var folder))
            return Fail("missing --folder");

        int? iterations = null;
        if (values.TryGetValue("--iterations", out var it))
        {
            if (!TryInt(it, 1, 10000, out var n))
                return Fail("--iterations must be a whole number from 1 to 10000");
            iterations = n;
        }

        var delay = 0;
        if (values.TryGetValue("--delay", out var d) && !TryInt(d, 0, 60000, out delay))
            return Fail("--delay must be a whole number from 0 to 60000");

        var (reporter, output, error) = ReporterOptions(values);
        if (error is not null)
            return Fail(error);

        values.TryGetValue("--environment", out var environment);
        values.TryGetValue("--data", out var data);
        return new(CliCommandKind.Run, new RunArguments(workspace, folder, environment, iterations, data, delay, stopOnFailure, reporter, output, flags.Contains("--no-plugins"), flags.Contains("--trust-workspace-plugins")), null);
    }

    private static CliParseResult ParsePlugin(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || args[1] is not ("validate" or "pack"))
            return Fail("expected 'plugin validate <path>' or 'plugin pack <folder> [--output <file>]'");
        var pack = args[1] == "pack";
        string? path = null;
        string? output = null;
        for (var i = 2; i < args.Count; i++)
        {
            var arg = args[i];
            if (pack && (arg == "--output" || arg.StartsWith("--output=", StringComparison.Ordinal)))
            {
                if (output is not null)
                    return Fail("option '--output' is given twice");
                if (arg.Length > 8)
                    output = arg[9..];
                else if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    output = args[++i];
                else
                    return Fail("option '--output' needs a value");
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal))
                return Fail($"unknown option '{arg}'");
            else if (path is not null)
                return Fail($"unexpected argument '{arg}'");
            else
                path = arg;
        }

        return path is null
            ? Fail(pack ? "missing <folder>" : "missing <path>")
            : new(CliCommandKind.Plugin, null, null, null, new PluginArguments(pack, path, output));
    }

    private static CliParseResult ParseAi(IReadOnlyList<string> args)
    {
        string? report = null;
        var allowed = false;
        var values = new Dictionary<string, string>();
        for (var i = 1; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                if (report is not null)
                    return Fail($"unexpected argument '{arg}'");
                report = arg;
                continue;
            }

            var eq = arg.IndexOf('=');
            var name = eq < 0 ? arg : arg[..eq];
            if (name == "--allow-ai")
            {
                if (eq >= 0)
                    return Fail($"option '{name}' takes no value");
                allowed = true;
                continue;
            }

            if (name is not ("--agent" or "--provider" or "--model" or "--base-url" or "--output"))
                return Fail($"unknown option '{name}'");
            string value;
            if (eq >= 0)
                value = arg[(eq + 1)..];
            else if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                value = args[++i];
            else
                return Fail($"option '{name}' needs a value");
            if (!values.TryAdd(name, value))
                return Fail($"option '{name}' is given twice");
        }

        if (report is null)
            return Fail("missing <report>");
        if (!allowed)
            return Fail("the AI sends the report to a model: pass --allow-ai to consent");
        values.TryGetValue("--agent", out var agent);
        values.TryGetValue("--model", out var model);
        values.TryGetValue("--base-url", out var baseUrl);
        values.TryGetValue("--output", out var output);
        var hasProvider = values.ContainsKey("--provider");
        if ((agent is null) == !hasProvider)
            return Fail(hasProvider ? "--agent and --provider cannot be used together" : "give --agent or --provider");
        if (agent is not null)
            return model is null && baseUrl is null
                ? new(CliCommandKind.Ai, null, null, null, null, new AiArguments(report, agent, null, null, null, output))
                : Fail("--model and --base-url go with --provider");
        if (!Yaapic.Core.Ai.AiProviderIds.TryParse(values["--provider"], out var kind))
            return Fail("--provider must be anthropic or openai-compatible");
        return string.IsNullOrWhiteSpace(model)
            ? Fail("--provider needs --model")
            : new(CliCommandKind.Ai, null, null, null, null, new AiArguments(report, null, kind, model, baseUrl, output));
    }

    private static CliParseResult ParseFlow(string workspace, Dictionary<string, string> values)
    {
        if (!values.TryGetValue("--flow", out var flow))
            return Fail("missing --flow");
        var (reporter, output, error) = ReporterOptions(values);
        if (error is not null)
            return Fail(error);
        values.TryGetValue("--environment", out var environment);
        return new(CliCommandKind.Flow, null, null, new FlowArguments(workspace, flow, environment, reporter, output));
    }

    private static (CliReporter? Reporter, string? Output, string? Error) ReporterOptions(Dictionary<string, string> values)
    {
        CliReporter? reporter = null;
        if (values.TryGetValue("--reporter", out var r))
        {
            reporter = r switch { "junit" => CliReporter.JUnit, "json" => CliReporter.Json, _ => null };
            if (reporter is null)
                return (null, null, "--reporter must be junit or json");
        }

        values.TryGetValue("--output", out var output);
        return output is not null && reporter is null ? (null, null, "--output needs --reporter") : (reporter, output, null);
    }

    private static bool TryInt(string text, int min, int max, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;

    private static CliParseResult Fail(string error) => new(CliCommandKind.Error, null, error);
}
