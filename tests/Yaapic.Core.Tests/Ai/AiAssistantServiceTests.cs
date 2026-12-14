using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Scripting;
using Yaapic.TestDoubles;
using Yaapic.TestDoubles.Ai;

namespace Yaapic.Core.Tests.Ai;

public class AiAssistantServiceTests
{
    private const string Proposal = "Here:\n```javascript\nyaapic.test('ok', () => {});\n```";

    private readonly FakeAiProvider _fake = new();
    private readonly InMemoryAiSettingsStore _store = new();
    private readonly InMemorySecretVault _vault = new();
    private readonly AiConversation _conversation = new();

    private static AiSettings Ready => AiSettings.Default with
    {
        Enabled = true,
        ConsentVersion = 1,
        Model = "m",
        Provider = AiProviderKind.OpenAiCompatible,
        BaseUrl = "http://localhost:11434/v1",
    };

    private async Task<(AiAssistantService Service, FakeAiProviderFactory Factory)> MakeAsync(AiSettings settings, VaultState vault = VaultState.Unlocked)
    {
        _vault.Arrange(vault);
        _store.Settings = settings;
        var factory = new FakeAiProviderFactory(_fake);
        var service = new AiAssistantService(_store, new AiKeyStore(_vault), _vault, factory, TimeProvider.System);
        await service.ReloadSettingsAsync(TestContext.Current.CancellationToken);
        return (service, factory);
    }

    private static AiOutboundPreview Prepare(AiAssistantService s, AiConversation c, string text = "hello") =>
        s.Prepare(c, AiTask.Chat, text, [new AiContextPart(AiContextKind.Request, "Request", "GET /a", 0)], ScriptLanguage.JavaScript, "English");

    private static Task Send(AiAssistantService s, AiConversation c, AiOutboundPreview p) =>
        SendCancellable(s, c, p, TestContext.Current.CancellationToken);

    private static Task SendCancellable(AiAssistantService s, AiConversation c, AiOutboundPreview p, CancellationToken ct) =>
        s.SendAsync(c, p, ScriptLanguage.JavaScript, ScriptPhase.PostResponse, ct);

    private static IEnumerable<AiStreamEvent> Answer(string text) =>
        [new AiTextDelta(text[..3]), new AiTextDelta(text[3..]), new AiUsage(10, 5), new AiCompleted(AiStopReason.EndTurn)];

    public static TheoryData<AiReadinessState> NotReadyStates => new()
    {
        AiReadinessState.Off, AiReadinessState.NeedsConsent, AiReadinessState.NeedsModel,
        AiReadinessState.NeedsKey, AiReadinessState.VaultLocked, AiReadinessState.Invalid,
    };

    [Theory]
    [MemberData(nameof(NotReadyStates))]
    public async Task Every_not_ready_state_throws_and_no_provider_is_called(AiReadinessState state)
    {
        var (settings, vault) = state switch
        {
            AiReadinessState.Off => (Ready with { Enabled = false }, VaultState.Unlocked),
            AiReadinessState.NeedsConsent => (Ready with { ConsentVersion = 0 }, VaultState.Unlocked),
            AiReadinessState.NeedsModel => (Ready with { Model = "" }, VaultState.Unlocked),
            AiReadinessState.NeedsKey => (Ready with { Provider = AiProviderKind.Anthropic, BaseUrl = null }, VaultState.Unlocked),
            AiReadinessState.VaultLocked => (Ready, VaultState.Locked),
            _ => (Ready with { MaxOutputTokens = 1 }, VaultState.Unlocked),
        };
        var (service, factory) = await MakeAsync(settings, vault);
        Assert.Equal(state, service.Readiness);

        var preview = new AiOutboundPreview(AiProviderKind.Anthropic, "h", "m", "s", [], "t", [], new HashSet<int>());
        var prepare = Assert.Throws<AiNotReadyException>(() => Prepare(service, _conversation));
        var send = await Assert.ThrowsAsync<AiNotReadyException>(() => Send(service, _conversation, preview));

        Assert.Equal(state, prepare.State);
        Assert.Equal(state, send.State);
        Assert.False(string.IsNullOrEmpty(prepare.Message));
        Assert.Equal(0, _fake.CallCount);
        Assert.Empty(factory.Calls);
        Assert.Empty(_conversation.Entries);
    }

    [Fact]
    public async Task Prepare_makes_no_call_and_describes_what_would_be_sent()
    {
        var (service, factory) = await MakeAsync(Ready);

        var preview = Prepare(service, _conversation);

        Assert.Equal(0, _fake.CallCount);
        Assert.Empty(factory.Calls);
        Assert.Equal(("localhost", "m", "hello"), (preview.Host, preview.Model, preview.UserText));
        Assert.Single(preview.Parts);
        Assert.Empty(_conversation.Entries);
    }

    [Fact]
    public async Task Send_streams_into_the_entry_records_usage_and_parses_a_proposal()
    {
        var (service, factory) = await MakeAsync(Ready with { MaxOutputTokens = 900 });
        _fake.Enqueue(Answer(Proposal));
        var preview = Prepare(service, _conversation).WithExcluded(0, true);

        await Send(service, _conversation, preview);

        var expected = preview.ToRequest(900);
        var sent = _fake.Requests.Single();
        Assert.Equal((expected.Model, expected.System, expected.MaxOutputTokens), (sent.Model, sent.System, sent.MaxOutputTokens));
        Assert.Equal(expected.Messages, sent.Messages);
        Assert.DoesNotContain("GET /a", _fake.Requests[0].Messages[^1].Text, StringComparison.Ordinal);
        Assert.Equal((AiProviderKind.OpenAiCompatible, new Uri("http://localhost:11434/v1"), (string?)null), factory.Calls.Single());
        Assert.Equal([AiRole.User, AiRole.Assistant], _conversation.Entries.Select(e => e.Role));
        Assert.Equal("hello", _conversation.Entries[0].Text);
        var answer = _conversation.Entries[1];
        Assert.Equal(Proposal, answer.Text);
        Assert.Equal(AiEntryState.Done, answer.State);
        Assert.Equal((10, 5, AiStopReason.EndTurn), (answer.InputTokens, answer.OutputTokens, answer.StopReason));
        Assert.Contains(answer.Segments, s => s is AiProposalSegment { Proposal: ScriptProposal });
        Assert.Equal((10, 5), (_conversation.TotalInputTokens, _conversation.TotalOutputTokens));
        Assert.False(service.IsBusy);
    }

    [Fact]
    public async Task Send_passes_the_stored_key_to_the_factory()
    {
        var (service, factory) = await MakeAsync(Ready);
        await new AiKeyStore(_vault).SetAsync(AiProviderKind.OpenAiCompatible, " sk-test ", TestContext.Current.CancellationToken);
        _fake.Enqueue(Answer("abcdef"));

        await Send(service, _conversation, Prepare(service, _conversation));

        Assert.Equal("sk-test", factory.Calls.Single().ApiKey);
    }

    [Fact]
    public async Task A_second_send_while_busy_is_refused()
    {
        var (service, _) = await MakeAsync(Ready);
        _fake.Enqueue(Answer("abcdef"), TimeSpan.FromMilliseconds(200));
        var first = Send(service, _conversation, Prepare(service, _conversation));

        Assert.True(service.IsBusy);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(service, _conversation, Prepare(service, _conversation)));
        await first;
        Assert.Equal(1, _fake.CallCount);
    }

    [Fact]
    public async Task Cancellation_stops_the_entry_and_keeps_the_partial_text()
    {
        var (service, _) = await MakeAsync(Ready);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        _fake.Enqueue([new AiTextDelta("par"), new AiTextDelta("tial"), new AiCompleted(AiStopReason.EndTurn)], TimeSpan.FromMilliseconds(100));
        var send = SendCancellable(service, _conversation, Prepare(service, _conversation), cts.Token);
        _conversation.Entries[1].Changed += (_, _) => cts.Cancel();

        await send;

        var answer = _conversation.Entries[1];
        Assert.Equal(AiEntryState.Stopped, answer.State);
        Assert.Equal("par", answer.Text);
        Assert.NotEmpty(answer.Segments);
        Assert.False(service.IsBusy);
    }

    [Theory]
    [InlineData(AiErrorKind.Unauthorized)]
    [InlineData(AiErrorKind.RateLimited)]
    [InlineData(AiErrorKind.Overloaded)]
    [InlineData(AiErrorKind.Network)]
    [InlineData(AiErrorKind.InvalidResponse)]
    public async Task Each_provider_error_fails_the_entry_without_retry(AiErrorKind kind)
    {
        var (service, _) = await MakeAsync(Ready);
        var error = new AiProviderException(kind, "boom");
        _fake.EnqueueError(error);

        await Send(service, _conversation, Prepare(service, _conversation));

        Assert.Equal(2, _conversation.Entries.Count);
        var answer = _conversation.Entries[1];
        Assert.Equal(AiEntryState.Failed, answer.State);
        Assert.Same(error, answer.Error);
        Assert.Equal(1, _fake.CallCount);
        Assert.False(service.IsBusy);
    }

    [Fact]
    public async Task History_keeps_answered_turns_and_caps_at_twenty_with_one_system_line()
    {
        var (service, _) = await MakeAsync(Ready);
        _fake.EnqueueError(new AiProviderException(AiErrorKind.Network, "x"));
        await Send(service, _conversation, Prepare(service, _conversation, "failed"));
        Assert.Empty(_conversation.HistoryForNextTurn());

        for (var i = 0; i < 12; i++)
        {
            _fake.Enqueue(Answer($"answer {i}"));
            await Send(service, _conversation, Prepare(service, _conversation, $"q{i}"));
        }

        var history = _conversation.HistoryForNextTurn();
        Assert.Equal(20, history.Count);
        Assert.Equal("q2", history[0].Text);
        Assert.Equal("answer 11", history[^1].Text);
        _ = _conversation.HistoryForNextTurn();
        Assert.Single(_conversation.Entries, e => e.Role is null);
        Assert.Equal(20, _fake.Requests[^1].Messages.Count - 1);
    }

    [Fact]
    public void Cost_needs_both_prices_and_both_counts()
    {
        Assert.Equal(0.0105m, AiCost.Estimate(1000, 500, 3m, 15m));
        Assert.Null(AiCost.Estimate(null, 500, 3m, 15m));
        Assert.Null(AiCost.Estimate(1000, null, 3m, 15m));
        Assert.Null(AiCost.Estimate(1000, 500, null, 15m));
        Assert.Null(AiCost.Estimate(1000, 500, 3m, null));
    }

    [Fact]
    public async Task Locking_the_vault_flips_readiness_and_raises_the_event()
    {
        var (service, _) = await MakeAsync(Ready);
        var raised = 0;
        service.ReadinessChanged += (_, _) => raised++;
        Assert.Equal(AiReadinessState.Ready, service.Readiness);

        _vault.Lock();

        Assert.Equal(AiReadinessState.VaultLocked, service.Readiness);
        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task MustPreview_follows_the_setting_and_the_first_message()
    {
        var (service, _) = await MakeAsync(Ready with { PreviewEachMessage = false });
        Assert.True(service.MustPreview(_conversation));
        _fake.Enqueue(Answer("abcdef"));
        await Send(service, _conversation, Prepare(service, _conversation));
        Assert.False(service.MustPreview(_conversation));

        var (always, _) = await MakeAsync(Ready with { PreviewEachMessage = true });
        Assert.True(always.MustPreview(_conversation));
    }

    [Fact]
    public async Task Models_and_connection_test_work_while_disabled_but_need_a_valid_draft()
    {
        var (service, factory) = await MakeAsync(AiSettings.Default);
        _fake.Models.AddRange(["a", "b"]);
        var draft = AiSettings.Default with { Provider = AiProviderKind.OpenAiCompatible, BaseUrl = "http://localhost:1234/v1", Model = "a" };

        Assert.Equal(["a", "b"], await service.ListModelsAsync(draft, "k", TestContext.Current.CancellationToken));
        _fake.Enqueue([new AiTextDelta("pong"), new AiCompleted(AiStopReason.EndTurn)]);
        await service.TestConnectionAsync(draft, null, TestContext.Current.CancellationToken);

        var ping = _fake.Requests.Single();
        Assert.Equal((16, "a", "ping"), (ping.MaxOutputTokens, ping.Model, ping.Messages[0].Text));
        Assert.Equal("k", factory.Calls[0].ApiKey);
        Assert.Null(factory.Calls[1].ApiKey);

        var bad = draft with { BaseUrl = "not a url" };
        await Assert.ThrowsAsync<ArgumentException>(() => service.ListModelsAsync(bad, null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() => service.TestConnectionAsync(bad, null, TestContext.Current.CancellationToken));
    }
}
