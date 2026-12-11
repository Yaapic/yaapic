using Yaapic.Core.Ai;
using Yaapic.TestDoubles.Ai;

namespace Yaapic.Core.Tests.Ai;

public class AiProviderPortTests
{
    private static readonly AiChatRequest Request = new("m", "sys", [new(AiRole.User, "hi")], 100);

    [Theory]
    [InlineData(AiErrorKind.RateLimited, true)]
    [InlineData(AiErrorKind.Overloaded, true)]
    [InlineData(AiErrorKind.ServerError, true)]
    [InlineData(AiErrorKind.Network, true)]
    [InlineData(AiErrorKind.Timeout, true)]
    [InlineData(AiErrorKind.Unauthorized, false)]
    [InlineData(AiErrorKind.Forbidden, false)]
    [InlineData(AiErrorKind.ModelNotFound, false)]
    [InlineData(AiErrorKind.RequestTooLarge, false)]
    [InlineData(AiErrorKind.BadRequest, false)]
    [InlineData(AiErrorKind.InvalidResponse, false)]
    public void IsRetryable_matches_the_kind(AiErrorKind kind, bool expected) =>
        Assert.Equal(expected, new AiProviderException(kind, "x").IsRetryable);

    [Theory]
    [InlineData(AiProviderKind.Anthropic, "anthropic")]
    [InlineData(AiProviderKind.OpenAiCompatible, "openai-compatible")]
    public void Provider_ids_round_trip(AiProviderKind kind, string id)
    {
        Assert.Equal(id, AiProviderIds.Id(kind));
        Assert.True(AiProviderIds.TryParse(id, out var parsed));
        Assert.Equal(kind, parsed);
    }

    [Fact]
    public void Unknown_provider_id_is_refused()
    {
        Assert.False(AiProviderIds.TryParse("gemini", out _));
        Assert.False(AiProviderIds.TryParse(null, out _));
    }

    [Fact]
    public async Task Fake_replays_events_in_order_and_records_the_request()
    {
        var fake = new FakeAiProvider().Enqueue([new AiTextDelta("a"), new AiUsage(1, 2), new AiCompleted(AiStopReason.EndTurn)]);
        var events = new List<AiStreamEvent>();
        await foreach (var e in fake.StreamAsync(Request, CancellationToken.None))
            events.Add(e);

        Assert.Equal([new AiTextDelta("a"), new AiUsage(1, 2), new AiCompleted(AiStopReason.EndTurn)], events);
        Assert.Equal(1, fake.CallCount);
        Assert.Same(Request, Assert.Single(fake.Requests));
    }

    [Fact]
    public async Task Fake_throws_the_scripted_exception_after_its_events()
    {
        var fake = new FakeAiProvider().EnqueueError(new AiProviderException(AiErrorKind.Unauthorized, "bad key", 401));
        var ex = await Assert.ThrowsAsync<AiProviderException>(async () =>
        {
            await foreach (var _ in fake.StreamAsync(Request, CancellationToken.None))
            {
            }
        });
        Assert.Equal(AiErrorKind.Unauthorized, ex.Kind);
        Assert.Equal(401, ex.HttpStatus);
    }

    [Fact]
    public async Task Fake_honours_cancellation_during_a_delay()
    {
        var fake = new FakeAiProvider().Enqueue([new AiTextDelta("a")], TimeSpan.FromMinutes(1));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in fake.StreamAsync(Request, cts.Token))
            {
            }
        });
    }

    [Fact]
    public async Task Factory_records_what_it_was_asked_for()
    {
        var fake = new FakeAiProvider { Models = { "m1" } };
        var factory = new FakeAiProviderFactory(fake);
        var provider = factory.Create(AiProviderKind.OpenAiCompatible, new("http://localhost:11434/v1"), "k");

        Assert.Same(fake, provider);
        Assert.Equal((AiProviderKind.OpenAiCompatible, new Uri("http://localhost:11434/v1"), "k"), Assert.Single(factory.Calls));
        Assert.Equal(["m1"], await provider.ListModelsAsync(CancellationToken.None));
    }
}
