using Yaapic.Composition;

namespace Yaapic.Cli.Tests;

public class CliProgramTests
{
    private static async Task<(int Code, string Out, string Err)> Run(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(args, o, e, new Dictionary<string, string?>(), CancellationToken.None);
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Help_prints_usage_and_succeeds()
    {
        var (code, o, e) = await Run("--help");
        Assert.Equal(0, code);
        Assert.Equal(CliProgram.HelpText(AppComposition.CreateAppInfo().Version.ToString()), o);
        Assert.StartsWith("yaapic-cli ", o);
        Assert.Contains("Exit codes: 0 passed", o);
        Assert.Equal("", e);
    }

    [Fact]
    public async Task Version_prints_the_version()
    {
        var (code, o, _) = await Run("--version");
        Assert.Equal(0, code);
        Assert.Equal($"yaapic-cli {AppComposition.CreateAppInfo().Version}\n", o);
    }

    [Fact]
    public async Task Usage_error_writes_two_stderr_lines_and_nothing_on_stdout()
    {
        var (code, o, e) = await Run("run");
        Assert.Equal(2, code);
        Assert.Equal("", o);
        Assert.Equal("error: missing <workspace>\nRun 'yaapic-cli --help' for usage.\n", e);
    }
}
