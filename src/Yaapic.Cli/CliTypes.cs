namespace Yaapic.Cli;

/// <summary>Process exit codes of <c>yaapic-cli</c> (ADR 0022).</summary>
internal enum CliExitCode
{
    Success = 0,
    Failures = 1,
    Usage = 2,
    Input = 3,
    Internal = 4,
    Canceled = 130,
}

/// <summary>Report format written by <c>--reporter</c>.</summary>
internal enum CliReporter
{
    Json,
    JUnit,
}

/// <summary>What the command line asks for.</summary>
internal enum CliCommandKind
{
    Help,
    Version,
    Run,
    Flow,
    Plugin,
    Ai,
    Error,
}

/// <summary>Parsed options of the <c>run</c> command.</summary>
internal sealed record RunArguments(
    string Workspace,
    string Folder,
    string? Environment,
    int? Iterations,
    string? DataFile,
    int DelayMs,
    bool StopOnFailure,
    CliReporter? Reporter,
    string? Output,
    bool NoPlugins = false,
    bool TrustWorkspacePlugins = false);

/// <summary>Parsed options of the <c>flow</c> command.</summary>
internal sealed record FlowArguments(string Workspace, string Flow, string? Environment, CliReporter? Reporter, string? Output);

/// <summary>Parsed options of the <c>plugin</c> command.</summary>
/// <param name="Pack">Whether the plugin is packed after validation (<c>pack</c>) rather than only validated.</param>
/// <param name="Path">The plugin folder or package.</param>
/// <param name="Output">The package file to write, or <see langword="null"/> for the default name.</param>
internal sealed record PluginArguments(bool Pack, string Path, string? Output);

/// <summary>Parsed options of the <c>ai</c> command.</summary>
/// <param name="Report">The run report (JSON or JUnit) to explain.</param>
/// <param name="Agent">The agent command line, or <see langword="null"/> when an API provider is used.</param>
/// <param name="Provider">The API provider kind, or <see langword="null"/> when an agent is used.</param>
/// <param name="Model">The model id of an API provider.</param>
/// <param name="BaseUrl">The base URL of an API provider, or <see langword="null"/> for its default.</param>
/// <param name="Output">The file that receives the answer, or <see langword="null"/> for standard output.</param>
internal sealed record AiArguments(string Report, string? Agent, Yaapic.Core.Ai.AiProviderKind? Provider, string? Model, string? BaseUrl, string? Output);

/// <summary>Outcome of parsing the command line.</summary>
internal sealed record CliParseResult(CliCommandKind Kind, RunArguments? Run, string? Error, FlowArguments? Flow = null, PluginArguments? Plugin = null, AiArguments? Ai = null);
