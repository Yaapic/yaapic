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
    [InlineData("", "missing command (expected 'run' or 'flow')")]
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
}
