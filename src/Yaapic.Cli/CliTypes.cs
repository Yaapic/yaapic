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

/// <summary>Outcome of parsing the command line.</summary>
internal sealed record CliParseResult(CliCommandKind Kind, RunArguments? Run, string? Error, FlowArguments? Flow = null, PluginArguments? Plugin = null);
