namespace Yaapic.Cli.Tests;

public class CliArgumentParserTests
{
    private static CliParseResult Parse(string line) => CliArgumentParser.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void Full_valid_line_with_both_value_forms_and_options_around_the_workspace()
    {
        var r = Parse("run --folder=A/B ws --environment dev --iterations 3 --data=d.csv --delay 10 --stop-on-failure --reporter=junit --output out.xml");
        Assert.Equal(CliCommandKind.Run, r.Kind);
        Assert.Equal(new RunArguments("ws", "A/B", "dev", 3, "d.csv", 10, true, CliReporter.JUnit, "out.xml"), r.Run);
    }

    [Fact]
    public void Defaults_when_options_are_absent()
    {
        var run = Parse("run ws --folder F").Run!;
        Assert.Equal(new RunArguments("ws", "F", null, null, null, 0, false, null, null), run);
    }

    [Theory]
    [InlineData("", "missing command (expected 'run', 'flow', 'plugin' or 'ai')")]
    [InlineData("go", "unknown command 'go'")]
    [InlineData("run --folder F", "missing <workspace>")]
    [InlineData("run ws other --folder F", "unexpected argument 'other'")]
    [InlineData("run ws --folder F --bogus", "unknown option '--bogus'")]
    [InlineData("run ws --folder", "option '--folder' needs a value")]
    [InlineData("run ws --folder --delay 1", "option '--folder' needs a value")]
    [InlineData("run ws --folder F --stop-on-failure=1", "option '--stop-on-failure' takes no value")]
    [InlineData("run ws --folder F --folder G", "option '--folder' is given twice")]
    [InlineData("run ws", "missing --folder")]
    [InlineData("run ws --folder F --iterations 0", "--iterations must be a whole number from 1 to 10000")]
    [InlineData("run ws --folder F --iterations 10001", "--iterations must be a whole number from 1 to 10000")]
    [InlineData("run ws --folder F --iterations=-1", "--iterations must be a whole number from 1 to 10000")]
    [InlineData("run ws --folder F --iterations 1e3", "--iterations must be a whole number from 1 to 10000")]
    [InlineData("run ws --folder F --iterations abc", "--iterations must be a whole number from 1 to 10000")]
    [InlineData("run ws --folder F --delay 60001", "--delay must be a whole number from 0 to 60000")]
    [InlineData("run ws --folder F --reporter JUNIT", "--reporter must be junit or json")]
    [InlineData("run ws --folder F --output o.xml", "--output needs --reporter")]
    public void Errors(string line, string error)
    {
        var r = Parse(line);
        Assert.Equal(CliCommandKind.Error, r.Kind);
        Assert.Equal(error, r.Error);
    }

    [Fact]
    public void Help_wins_over_errors() => Assert.Equal(CliCommandKind.Help, Parse("bogus --nope -h").Kind);

    [Fact]
    public void Version() => Assert.Equal(CliCommandKind.Version, Parse("--version").Kind);

    [Fact]
    public void Flow_line_with_both_value_forms_in_any_order()
    {
        var r = Parse("flow --flow=Smoke ws --environment dev --reporter junit --output out.xml");
        Assert.Equal(CliCommandKind.Flow, r.Kind);
        Assert.Equal(new FlowArguments("ws", "Smoke", "dev", CliReporter.JUnit, "out.xml"), r.Flow);
        Assert.Equal(new FlowArguments("ws", "F", null, null, null), Parse("flow ws --flow F").Flow);
    }

    [Theory]
    [InlineData("flow ws", "missing --flow")]
    [InlineData("flow --flow F", "missing <workspace>")]
    [InlineData("flow ws --flow F --output o.xml", "--output needs --reporter")]
    [InlineData("flow ws --flow F --folder A", "Option '--folder' is not valid for the flow command.")]
    [InlineData("flow ws --flow F --iterations 2", "Option '--iterations' is not valid for the flow command.")]
    [InlineData("flow ws --flow F --data d.csv", "Option '--data' is not valid for the flow command.")]
    [InlineData("flow ws --flow F --delay 1", "Option '--delay' is not valid for the flow command.")]
    [InlineData("flow ws --flow F --stop-on-failure", "Option '--stop-on-failure' is not valid for the flow command.")]
    [InlineData("run ws --folder F --flow X", "unknown option '--flow'")]
    public void Flow_errors(string line, string error)
    {
        var r = Parse(line);
        Assert.Equal(CliCommandKind.Error, r.Kind);
        Assert.Equal(error, r.Error);
    }

    [Fact]
    public void Help_and_version_work_after_flow() =>
        Assert.Equal([CliCommandKind.Help, CliCommandKind.Version], [Parse("flow ws --help").Kind, Parse("flow --version").Kind]);

    [Fact]
    public void Plugin_options_and_commands_are_parsed()
    {
        var run = Parse("run ws --folder F --no-plugins").Run!;
        Assert.True(run.NoPlugins);
        Assert.False(run.TrustWorkspacePlugins);
        Assert.True(Parse("run ws --trust-workspace-plugins --folder F").Run!.TrustWorkspacePlugins);
        Assert.Equal(new PluginArguments(false, "p", null), Parse("plugin validate p").Plugin);
        Assert.Equal(new PluginArguments(true, "p", "o.yaapic-plugin"), Parse("plugin pack p --output o.yaapic-plugin").Plugin);
        Assert.Equal(new PluginArguments(true, "p", "o"), Parse("plugin pack --output=o p").Plugin);
    }

    [Theory]
    [InlineData("run ws --folder F --no-plugins --trust-workspace-plugins", "--no-plugins and --trust-workspace-plugins cannot be used together")]
    [InlineData("run ws --folder F --no-plugins --no-plugins", "option '--no-plugins' is given twice")]
    [InlineData("run ws --folder F --no-plugins=1", "option '--no-plugins' takes no value")]
    [InlineData("flow ws --flow F --no-plugins", "Option '--no-plugins' is not valid for the flow command.")]
    [InlineData("plugin", "expected 'plugin validate <path>' or 'plugin pack <folder> [--output <file>]'")]
    [InlineData("plugin list", "expected 'plugin validate <path>' or 'plugin pack <folder> [--output <file>]'")]
    [InlineData("plugin validate", "missing <path>")]
    [InlineData("plugin pack", "missing <folder>")]
    [InlineData("plugin validate a b", "unexpected argument 'b'")]
    [InlineData("plugin validate a --output o", "unknown option '--output'")]
    [InlineData("plugin pack a --output", "option '--output' needs a value")]
    [InlineData("plugin pack a --output o --output p", "option '--output' is given twice")]
    public void Plugin_errors(string line, string error)
    {
        var r = Parse(line);
        Assert.Equal(CliCommandKind.Error, r.Kind);
        Assert.Equal(error, r.Error);
    }
}
