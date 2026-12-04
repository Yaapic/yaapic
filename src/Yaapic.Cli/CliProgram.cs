using Yaapic.Composition;
using Yaapic.Localization;

namespace Yaapic.Cli;

/// <summary>Entry logic of <c>yaapic-cli</c>, free of process state so tests can drive it.</summary>
internal static class CliProgram
{
    /// <summary>Runs the command line.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="stdout">Standard output.</param>
    /// <param name="stderr">Standard error.</param>
    /// <param name="environment">The process environment variables.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="currentDirectory">Directory for relative report paths; <see langword="null"/> means the process current directory.</param>
    /// <returns>The process exit code.</returns>
    public static Task<int> RunAsync(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr, IReadOnlyDictionary<string, string?> environment, CancellationToken ct, string? currentDirectory = null)
    {
        Localizer.Use(UiLanguage.English);
        var parsed = CliArgumentParser.Parse(args);
        var version = AppComposition.CreateAppInfo().Version;
        switch (parsed.Kind)
        {
            case CliCommandKind.Help:
                stdout.Write(HelpText(version.ToString()));
                return Task.FromResult((int)CliExitCode.Success);
            case CliCommandKind.Version:
                stdout.WriteLine($"yaapic-cli {version}");
                return Task.FromResult((int)CliExitCode.Success);
            case CliCommandKind.Error:
                stderr.WriteLine($"error: {parsed.Error}");
                stderr.WriteLine("Run 'yaapic-cli --help' for usage.");
                return Task.FromResult((int)CliExitCode.Usage);
            case CliCommandKind.Flow:
                return FlowCommand.ExecuteAsync(parsed.Flow!, stdout, stderr, environment, currentDirectory ?? Environment.CurrentDirectory, ct);
            default:
                return RunCommand.ExecuteAsync(parsed.Run!, stdout, stderr, environment, currentDirectory ?? Environment.CurrentDirectory, ct);
        }
    }

    internal static string HelpText(string version) => $"""
        yaapic-cli {version}: run Yaapic folders and flows from the command line.

        Usage:
          yaapic-cli run <workspace> --folder <path> [options]
          yaapic-cli flow <workspace> --flow <name|id> [options]
          yaapic-cli --help | --version

        Options (flow accepts --flow, --environment, --reporter and --output only):
          --flow <name|id>       Flow to run, by name or id (flow command, required)
          --folder <path>        Folder to run, e.g. "Collection/Sub" (required)
          --environment <name>   Environment to use (default: none)
          --iterations <n>       1 to 10000 (default: the data row count, else 1)
          --data <file>          CSV or JSON iteration data file
          --delay <ms>           Delay between two requests, 0 to 60000 (default: 0)
          --stop-on-failure      Stop at the first failed or errored request
          --reporter <kind>      junit or json
          --output <file>        Report file (needs --reporter; default: a generated name in the current directory)

        Secrets are not read from the vault: set YAAPIC_VAR_<name> to give variable <name> a value.

        Exit codes: 0 passed, 1 failures, 2 usage error, 3 input or I/O error, 4 unexpected error, 130 canceled.

        """.ReplaceLineEndings("\n");
}
