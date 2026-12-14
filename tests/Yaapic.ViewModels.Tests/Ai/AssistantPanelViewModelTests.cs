using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.TestDoubles.Ai;
using Yaapic.ViewModels.Ai;

namespace Yaapic.ViewModels.Tests.Ai;

public sealed class AssistantPanelViewModelTests
{
    private const string ScriptAnswer = "Here:\n```javascript\nyaapic.test('ok', () => {});\n```";

    private readonly FakeAiProvider _fake = new();
    private readonly InMemoryAiSettingsStore _store = new();
    private readonly InMemorySecretVault _vault = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero));
    private readonly FakeDialogs _dialogs = new();
    private readonly AiAssistantService _service;
    private readonly AiTaskContext _contexts = new(new AiContextBuilder(new AiRedactor(new NoSecrets())));

    public AssistantPanelViewModelTests()
    {
        _vault.Arrange(VaultState.Unlocked);
        _service = new AiAssistantService(_store, new AiKeyStore(_vault), _vault, new FakeAiProviderFactory(_fake), _time);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static AiSettings Ready => AiSettings.Default with
    {
        Enabled = true,
        ConsentVersion = AiSettings.CurrentConsentVersion,
        Model = "m",
        Provider = AiProviderKind.OpenAiCompatible,
        BaseUrl = "http://localhost:11434/v1",
    };

    private static IEnumerable<AiStreamEvent> Answer(string text, bool usage = true) =>
        [new AiTextDelta(text[..3]), new AiTextDelta(text[3..]), .. usage ? [new AiUsage(10, 5)] : Array.Empty<AiStreamEvent>(), new AiCompleted(AiStopReason.EndTurn)];

    private AssistantPanelViewModel Make() => new(
        _service, _contexts,
        () => new AiEditorState(HttpRequestDefinition.Create("R"), null, null, [], []),
        _dialogs, new FakeProposalTarget(), _time);

    private async Task<AssistantPanelViewModel> MakeReadyAsync(AiSettings? settings = null)
    {
        _store.Settings = settings ?? Ready;
        await _service.ReloadSettingsAsync(Ct);
        return Make();
    }

    private static async Task TypeAndSendAsync(AssistantPanelViewModel vm, string text = "hello")
    {
        vm.InputText = text;
        await vm.SendCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Not_ready_panel_explains_itself_and_makes_no_call()
    {
        _store.Settings = AiSettings.Default;
        await _service.ReloadSettingsAsync(Ct);
        var vm = Make();
        Assert.False(vm.IsReady);
        Assert.Equal(Strings.AiPanelOff, vm.NotReadyText);

        await TypeAndSendAsync(vm);

        Assert.Equal(0, _fake.CallCount);
        Assert.Equal(0, _dialogs.PreviewCalls);
        var line = Assert.Single(vm.Entries);
        Assert.Equal(AssistantEntryKind.System, line.Kind);
        Assert.Equal(Strings.AiPanelOff, line.Text);
    }

    [Fact]
    public void Set_up_raises_the_settings_request()
    {
        var vm = Make();
        var raised = 0;
        vm.SettingsRequested += (_, _) => raised++;
        vm.SetUpCommand.Execute(null);
        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Readiness_follows_the_vault_live()
    {
        var vm = await MakeReadyAsync();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        Assert.True(vm.IsReady);

        _vault.Lock();

        Assert.False(vm.IsReady);
        Assert.Equal(AiReadinessState.VaultLocked, vm.Readiness);
        Assert.Contains(nameof(AssistantPanelViewModel.IsReady), changed);
        Assert.Equal(new AiNotReadyException(AiReadinessState.VaultLocked).Message, vm.NotReadyText);
    }

    [Fact]
    public async Task Accepted_preview_streams_the_answer_and_reports_usage()
    {
        _fake.Enqueue(Answer("Hello there"));
        var vm = await MakeReadyAsync();

        await TypeAndSendAsync(vm, "hi");

        Assert.Equal(1, _dialogs.PreviewCalls);
        Assert.Equal(2, vm.Entries.Count);
        Assert.Equal(AssistantEntryKind.User, vm.Entries[0].Kind);
        Assert.Equal("hi", vm.Entries[0].Text);
        Assert.Equal("Hello there", vm.Entries[1].Text);
        Assert.False(vm.Entries[1].IsStreaming);
        Assert.Equal("", vm.InputText);
        Assert.False(vm.IsBusy);
        Assert.Equal("Tokens: 10 in, 5 out (conversation: 10 in, 5 out)", vm.StatusText);
        Assert.EndsWith(" - m", vm.ProviderText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelled_preview_sends_nothing_and_keeps_the_input()
    {
        _dialogs.Accept = false;
        var vm = await MakeReadyAsync();

        await TypeAndSendAsync(vm, "hi");

        Assert.Equal(0, _fake.CallCount);
        Assert.Empty(vm.Entries);
        Assert.Equal("hi", vm.InputText);
    }

    [Fact]
    public async Task Stop_keeps_the_partial_answer_as_stopped()
    {
        _fake.Enqueue(Answer("Hello there"), TimeSpan.FromMilliseconds(200));
        var vm = await MakeReadyAsync();
        vm.InputText = "hi";

        var send = vm.SendCommand.ExecuteAsync(null);
        await ManualTimeProvider.WaitUntilAsync(() => vm.IsBusy && vm.Entries.Count == 2, "the answer to start", Ct);
        vm.StopCommand.Execute(null);
        await send;

        Assert.Equal(Strings.AiPanelStopped, vm.Entries[1].StateText);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Proposal_segment_opens_the_review()
    {
        _fake.Enqueue(Answer(ScriptAnswer));
        var vm = await MakeReadyAsync();

        await TypeAndSendAsync(vm);

        var card = Assert.Single(vm.Entries[1].Segments, s => s.Kind == AssistantSegmentKind.Proposal);
        Assert.Equal(Strings.AiPanelProposedScript("JavaScript"), card.Title);
        Assert.NotNull(card.ReviewCommand);
        await card.ReviewCommand.ExecuteAsync(null);
        Assert.IsType<ScriptProposal>(Assert.Single(_dialogs.Reviews).Proposal);
    }

    [Fact]
    public async Task Rate_limit_enables_retry_after_the_wait_and_resends_the_same_preview()
    {
        _fake.EnqueueError(new AiProviderException(AiErrorKind.RateLimited, "Slow down", 429, TimeSpan.FromSeconds(5)));
        _fake.Enqueue(Answer("Hello there"));
        var vm = await MakeReadyAsync();

        await TypeAndSendAsync(vm, "hi");

        var failed = vm.Entries[1];
        Assert.Equal("Slow down", failed.StateText);
        Assert.True(failed.IsRetryVisible);
        Assert.False(failed.RetryCommand.CanExecute(null));
        Assert.Equal(Strings.AiPanelRetryIn(5), failed.RetryText);

        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.True(failed.RetryCommand.CanExecute(null));
        Assert.Equal(Strings.AiPanelRetry, failed.RetryText);

        failed.RetryCommand.Execute(null);
        await ManualTimeProvider.WaitUntilAsync(() => _fake.CallCount == 2 && !vm.IsBusy, "the retry to finish", Ct);

        Assert.Equal(1, _dialogs.PreviewCalls);
        Assert.Equal(_fake.Requests[0].Messages, _fake.Requests[1].Messages);
        Assert.Equal("Hello there", vm.Entries[^1].Text);
    }

    [Fact]
    public async Task Status_text_covers_unknown_usage_and_prices()
    {
        _fake.Enqueue(Answer("Hello there", usage: false));
        var vm = await MakeReadyAsync();
        Assert.Equal(Strings.AiPanelTokensUnknown, vm.StatusText);
        await TypeAndSendAsync(vm);
        Assert.Equal(Strings.AiPanelTokensUnknown, vm.StatusText);

        _fake.Enqueue(Answer("Hello there"));
        await TypeAndSendAsync(vm);
        Assert.DoesNotContain("Cost", vm.StatusText, StringComparison.Ordinal);

        _fake.Enqueue(Answer("Hello there"));
        _store.Settings = Ready with { InputPricePerMillion = 3m, OutputPricePerMillion = 15m };
        await _service.ReloadSettingsAsync(Ct);
        await TypeAndSendAsync(vm);
        Assert.EndsWith(" - " + Strings.AiPanelCost(0.0002m.ToString("0.####", System.Globalization.CultureInfo.CurrentCulture)), vm.StatusText, StringComparison.Ordinal);
        Assert.StartsWith("Tokens: 10 in, 5 out (conversation: 20 in, 10 out)", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task New_conversation_clears_entries_and_totals()
    {
        _fake.Enqueue(Answer("Hello there"));
        var vm = await MakeReadyAsync();
        await TypeAndSendAsync(vm);

        vm.NewConversationCommand.Execute(null);

        Assert.Empty(vm.Entries);
        Assert.Equal(Strings.AiPanelTokensUnknown, vm.StatusText);
    }

    [Fact]
    public async Task Removing_a_chip_leaves_its_part_out_of_the_next_message()
    {
        _fake.Enqueue(Answer("Hello there"));
        var vm = await MakeReadyAsync();
        vm.Refresh();
        var chip = Assert.Single(vm.ContextChips);
        Assert.Equal(Strings.AiContextRequestTitle("R"), chip.Title);

        chip.RemoveCommand.Execute(null);
        await TypeAndSendAsync(vm);

        Assert.DoesNotContain(chip, vm.ContextChips);
        Assert.Empty(_dialogs.LastPreview!.Parts);
        Assert.DoesNotContain("###", _fake.Requests[0].Messages[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Excluding_the_active_request_hides_its_chip()
    {
        var vm = await MakeReadyAsync();
        vm.Refresh();
        Assert.Single(vm.ContextChips);
        vm.IncludeActiveRequest = false;
        Assert.Empty(vm.ContextChips);
    }

    [Fact]
    public async Task Run_opens_the_panel_and_sends_the_plan()
    {
        _fake.Enqueue(Answer("Hello there"));
        var vm = await MakeReadyAsync();
        var plan = _contexts.Chat(new AiEditorState(HttpRequestDefinition.Create("R"), null, null, [], []), true);

        await vm.RunAsync(plan, "Explain");

        Assert.True(vm.IsOpen);
        Assert.Single(_dialogs.LastPreview!.Parts);
        Assert.Equal("Explain", vm.Entries[0].Text);
    }

    [Fact]
    public async Task Background_stream_updates_are_posted_to_the_ui_context()
    {
        var context = new RecordingContext();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            _fake.Enqueue(Answer("Hello there"), TimeSpan.FromMilliseconds(1));
            var vm = await MakeReadyAsync();
            var outside = 0;
            void Watch(AssistantEntryViewModel e) => e.PropertyChanged += (_, _) =>
            {
                if (!RecordingContext.InPost)
                {
                    outside++;
                }
            };
            vm.Entries.CollectionChanged += (_, a) => a.NewItems?.OfType<AssistantEntryViewModel>().ToList().ForEach(Watch);

            await TypeAndSendAsync(vm);

            Assert.True(context.Posts > 0);
            Assert.Equal(0, outside);
            Assert.Equal("Hello there", vm.Entries[1].Text);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private sealed class NoSecrets : ISecretRedactor
    {
        public string Redact(string text) => text;
    }

    private sealed class RecordingContext : SynchronizationContext
    {
        [ThreadStatic]
        private static bool _inPost;

        private int _posts;

        public static bool InPost => _inPost;

        public int Posts => _posts;

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref _posts);
            var was = _inPost;
            _inPost = true;
            try
            {
                d(state);
            }
            finally
            {
                _inPost = was;
            }
        }
    }

    private sealed class FakeDialogs : IAssistantDialogs
    {
        public bool Accept { get; set; } = true;

        public int PreviewCalls { get; private set; }

        public AiOutboundPreview? LastPreview { get; private set; }

        public List<ProposalReviewViewModel> Reviews { get; } = [];

        public Task<AiOutboundPreview?> ShowPreviewAsync(AiOutboundPreviewViewModel preview)
        {
            PreviewCalls++;
            LastPreview = preview.Preview;
            return Task.FromResult(Accept ? preview.Preview : null);
        }

        public Task ShowReviewAsync(ProposalReviewViewModel review)
        {
            Reviews.Add(review);
            return Task.CompletedTask;
        }

        public Task SetClipboardTextAsync(string text) => Task.CompletedTask;
    }
}
