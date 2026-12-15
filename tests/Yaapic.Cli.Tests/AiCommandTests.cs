using Yaapic.Core.Ai;

namespace Yaapic.Cli.Tests;

public sealed class AiCommandTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "yaapic-cli-ai-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public AiCommandTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static CliParseResult Parse(string line) => CliArgumentParser.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void Agent_line_is_parsed()
    {
        var a = Parse("ai r.json --allow-ai --agent=claude --output a.md").Ai!;
        Assert.Equal(new AiArguments("r.json", "claude", null, null, null, "a.md"), a);
    }

    [Fact]
    public void Provider_line_is_parsed()
    {
        var a = Parse("ai r.json --provider openai-compatible --model m --base-url http://localhost:1/v1 --allow-ai").Ai!;
        Assert.Equal(new AiArguments("r.json", null, AiProviderKind.OpenAiCompatible, "m", "http://localhost:1/v1", null), a);
    }

    [Theory]
    [InlineData("ai --allow-ai --agent x", "missing <report>")]
    [InlineData("ai r.json --agent x", "the AI sends the report to a model: pass --allow-ai to consent")]
    [InlineData("ai r.json --allow-ai", "give --agent or --provider")]
    [InlineData("ai r.json --allow-ai --agent x --provider anthropic", "--agent and --provider cannot be used together")]
    [InlineData("ai r.json --allow-ai --provider anthropic", "--provider needs --model")]
    [InlineData("ai r.json --allow-ai --provider bogus --model m", "--provider must be anthropic or openai-compatible")]
    [InlineData("ai r.json --allow-ai --agent x --model m", "--model and --base-url go with --provider")]
    [InlineData("ai r.json --allow-ai --bogus", "unknown option '--bogus'")]
    public void Bad_lines_are_refused(string line, string error)
    {
        var r = Parse(line);
        Assert.Equal(CliCommandKind.Error, r.Kind);
        Assert.Equal(error, r.Error);
    }

    [Fact]
    public async Task The_report_is_redacted_sent_and_the_answer_printed()
    {
        var report = Path.Combine(_dir, "r.json");
        await File.WriteAllTextAsync(report, "{\"failed\":\"GET /x\",\"token\":\"hunter2-secret\"}", Ct);
        var provider = new ScriptedProvider("It failed because of X.");
        var (stdout, stderr) = (new StringWriter(), new StringWriter());
        var env = new Dictionary<string, string?> { ["YAAPIC_VAR_token"] = "hunter2-secret" };

        var code = await AiCommand.ExecuteAsync(new AiArguments(report, "unused", null, null, null, null), stdout, stderr, env, _dir, Ct, provider);

        Assert.Equal(0, code);
        Assert.Equal("It failed because of X.", stdout.ToString().Trim());
        var sent = Assert.Single(provider.Requests).Messages[0].Text;
        Assert.Contains("GET /x", sent);
        Assert.DoesNotContain("hunter2-secret", sent);
        Assert.Contains("1 redactions", stderr.ToString());
    }

    [Fact]
    public async Task The_answer_goes_to_the_output_file()
    {
        var report = Path.Combine(_dir, "r.xml");
        await File.WriteAllTextAsync(report, "<testsuites/>", Ct);
        var stdout = new StringWriter();

        var code = await AiCommand.ExecuteAsync(
            new AiArguments(report, "unused", null, null, null, "out/a.md"), stdout, new StringWriter(), new Dictionary<string, string?>(), _dir, Ct, new ScriptedProvider("ok"));

        Assert.Equal(0, code);
        Assert.Equal("ok", await File.ReadAllTextAsync(Path.Combine(_dir, "out", "a.md"), Ct));
    }

    [Fact]
    public async Task A_missing_report_is_an_input_error_and_calls_nothing()
    {
        var provider = new ScriptedProvider("x");
        var code = await AiCommand.ExecuteAsync(
            new AiArguments("nope.json", "unused", null, null, null, null), new StringWriter(), new StringWriter(), new Dictionary<string, string?>(), _dir, Ct, provider);

        Assert.Equal(3, code);
        Assert.Empty(provider.Requests);
    }

    [Fact]
    public async Task A_remote_provider_without_a_key_is_an_input_error()
    {
        var report = Path.Combine(_dir, "r.json");
        await File.WriteAllTextAsync(report, "{}", Ct);
        var stderr = new StringWriter();

        var code = await AiCommand.ExecuteAsync(
            new AiArguments(report, null, AiProviderKind.Anthropic, "m", null, null), new StringWriter(), stderr, new Dictionary<string, string?>(), _dir, Ct);

        Assert.Equal(3, code);
        Assert.Contains("YAAPIC_AI_KEY", stderr.ToString());
    }

    [Fact]
    public async Task A_provider_failure_exits_4()
    {
        var report = Path.Combine(_dir, "r.json");
        await File.WriteAllTextAsync(report, "{}", Ct);
        var stderr = new StringWriter();

        var code = await AiCommand.ExecuteAsync(
            new AiArguments(report, "unused", null, null, null, null), new StringWriter(), stderr, new Dictionary<string, string?>(), _dir, Ct, new ScriptedProvider(null));

        Assert.Equal(4, code);
        Assert.Contains("the AI call failed", stderr.ToString());
    }

    private sealed class ScriptedProvider(string? answer) : IAiProvider
    {
        public List<AiChatRequest> Requests { get; } = [];

        public AiProviderKind Kind => AiProviderKind.CliAgent;

        public async IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            Requests.Add(request);
            await Task.Yield();
            if (answer is null)
            {
                throw new AiProviderException(AiErrorKind.Network, "boom");
            }

            yield return new AiTextDelta(answer);
            yield return new AiCompleted(AiStopReason.EndTurn);
        }

        public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);
    }
}
