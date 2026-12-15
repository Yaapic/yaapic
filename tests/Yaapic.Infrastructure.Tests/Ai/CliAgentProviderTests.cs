using Yaapic.Core.Ai;
using Yaapic.Infrastructure.Ai;

namespace Yaapic.Infrastructure.Tests.Ai;

public class CliAgentProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly AiChatRequest Request = new("", "system", [new AiMessage(AiRole.User, "hello")], 256);

    [Theory]
    [InlineData("claude -p", new[] { "claude", "-p" })]
    [InlineData("  a   \"b c\"  d ", new[] { "a", "b c", "d" })]
    [InlineData("a \"\" b", new[] { "a", "", "b" })]
    [InlineData("", new string[0])]
    public void Split_groups_quoted_words(string line, string[] expected) =>
        Assert.Equal(expected, CliAgentProvider.Split(line));

    [Fact]
    public async Task Output_of_the_program_is_the_answer()
    {
        var events = new List<AiStreamEvent>();
        await foreach (var e in new CliAgentProvider("dotnet --version").StreamAsync(Request, Ct))
        {
            events.Add(e);
        }

        Assert.Contains(events, e => e is AiTextDelta { Text.Length: > 0 });
        Assert.IsType<AiCompleted>(events[^1]);
    }

    [Fact]
    public async Task A_failing_program_is_reported()
    {
        var ex = await Assert.ThrowsAsync<AiProviderException>(async () =>
        {
            await foreach (var _ in new CliAgentProvider("dotnet no-such-command-yaapic").StreamAsync(Request, Ct))
            {
            }
        });
        Assert.Equal(AiErrorKind.InvalidResponse, ex.Kind);
    }

    [Fact]
    public async Task A_missing_program_is_reported()
    {
        var ex = await Assert.ThrowsAsync<AiProviderException>(async () =>
        {
            await foreach (var _ in new CliAgentProvider("yaapic-no-such-agent").StreamAsync(Request, Ct))
            {
            }
        });
        Assert.Equal(AiErrorKind.Network, ex.Kind);
    }
}
