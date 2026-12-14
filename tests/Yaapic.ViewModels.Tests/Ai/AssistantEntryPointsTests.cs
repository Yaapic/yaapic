using Yaapic.Core.Ai;
using Yaapic.Core.Http;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.TestDoubles.Ai;
using Yaapic.ViewModels.Ai;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Environments;
using Yaapic.ViewModels.History;
using Yaapic.ViewModels.Palette;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Shell;
using Yaapic.ViewModels.Tabs;

namespace Yaapic.ViewModels.Tests.Ai;

public sealed class AssistantEntryPointsTests
{
    private static readonly HttpResponseData Ok = new(200, "OK", [], [], TimeSpan.FromMilliseconds(5), "https://x.test");

    private readonly FakeAiProvider _fake = new();
    private readonly InMemoryAiSettingsStore _store = new();
    private readonly InMemorySecretVault _vault = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero));
    private readonly AiAssistantService _service;
    private readonly Dialogs _dialogs = new();
    private readonly ShellViewModel _shell;
    private readonly AssistantPanelViewModel _panel;
    private readonly AssistantEntryPoints _entry;
    private readonly AiRequestGenerator _generator;

    public AssistantEntryPointsTests()
    {
        _vault.Arrange(VaultState.Unlocked);
        _service = new AiAssistantService(_store, new AiKeyStore(_vault), _vault, new FakeAiProviderFactory(_fake), _time);
        var redactor = new AiRedactor(new NoSecrets());
        var builder = new AiContextBuilder(redactor);
        var contexts = new AiTaskContext(builder);
        _generator = new AiRequestGenerator(builder);
        var requests = new InMemoryRequestStore();
        var dialogs = new FakeDialogService();
        var sender = new RequestSender(new FakeHttpTransport((_, _) => throw new NotSupportedException()));
        var scopes = new FakeVariableScopeProvider();
        var tabs = new TabsViewModel(
            requests, dialogs, (definition, isNew) => RequestEditorViewModel.FromDefinition(definition, sender, scopes, isNew));
        var parts = new ShellParts();
        var collections = new CollectionTreeViewModel(new InMemoryCollectionStore(requests), requests, tabs, dialogs);
        _shell = new ShellViewModel(
            tabs, new RequestListViewModel(requests, tabs, dialogs), collections,
            new HistoryViewModel(new InMemoryHistoryStore(), TimeProvider.System, tabs, dialogs),
            new EnvironmentsViewModel(new InMemoryEnvironmentStore(), dialogs), new GlobalsViewModel(new InMemoryGlobalsStore()),
            new InMemorySessionStore(), dialogs, parts.Console, parts.VaultViewModel, parts.Engines, parts.Updates);
        var target = new ShellProposalTarget(tabs, scopes, dialogs);
        _panel = new AssistantPanelViewModel(_service, contexts, () => target.State(), _dialogs, target, _time);
        _entry = new AssistantEntryPoints(_service, _panel, contexts, target);
        _shell.AttachAssistant(_panel, _entry, () => new NewRequestFromTextViewModel(_generator, tabs, _panel, () => target.State()));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IEnumerable<AiStreamEvent> Answer(string text = "Fine") =>
        [new AiTextDelta(text), new AiUsage(1, 1), new AiCompleted(AiStopReason.EndTurn)];

    private async Task MakeReadyAsync()
    {
        _store.Settings = AiSettings.Default with
        {
            Enabled = true,
            ConsentVersion = AiSettings.CurrentConsentVersion,
            Model = "m",
            Provider = AiProviderKind.OpenAiCompatible,
            BaseUrl = "http://localhost:11434/v1",
        };
        await _service.ReloadSettingsAsync(Ct);
    }

    private RequestEditorViewModel OpenTab()
    {
        _shell.Tabs.NewTab();
        return _shell.Tabs.ActiveTab!;
    }

    private static string[] Titles(ShellViewModel shell) => [.. new CommandsPaletteSource(shell).GetItems().Select(i => i.Title)];

    [Fact]
    public void Toggle_opens_the_panel_and_it_is_visible_only_in_the_requests_section()
    {
        Assert.False(_shell.IsAssistantVisible);

        _shell.ToggleAssistantCommand.Execute(null);
        Assert.True(_shell.IsAssistantVisible);

        var changed = new List<string?>();
        _shell.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        _shell.Section = ShellSection.Flows;
        Assert.False(_shell.IsAssistantVisible);
        Assert.Contains(nameof(ShellViewModel.IsAssistantVisible), changed);

        _shell.Section = ShellSection.Requests;
        Assert.True(_shell.IsAssistantVisible);

        _shell.ToggleAssistantCommand.Execute(null);
        Assert.False(_shell.IsAssistantVisible);
    }

    [Fact]
    public async Task Quick_actions_are_hidden_and_make_no_call_when_the_assistant_is_not_ready()
    {
        var tab = OpenTab();
        tab.Response.ShowReport(new SendReport(new SendResult(Ok, null), []));

        Assert.False(_shell.IsAiReady);
        Assert.False(tab.Response.IsExplainVisible);
        Assert.False(tab.Response.ExplainCommand.CanExecute(null));
        Assert.False(tab.IsGenerateTestsVisible);
        Assert.False(tab.GenerateTestsCommand.CanExecute(null));
        await _entry.ExplainAsync(tab);
        await _entry.GenerateTestsAsync(tab);
        Assert.Equal(0, _fake.CallCount);
        Assert.Equal(0, _dialogs.PreviewCalls);
    }

    [Fact]
    public async Task Explain_needs_a_response_or_a_failure_and_sends_it_through_the_preview()
    {
        await MakeReadyAsync();
        var tab = OpenTab();
        Assert.True(_shell.IsAiReady);
        Assert.False(tab.Response.IsExplainVisible);

        tab.Response.ShowReport(new SendReport(new SendResult(Ok, null), []));
        Assert.True(tab.Response.IsExplainVisible);
        _fake.Enqueue(Answer());
        await tab.Response.ExplainCommand.ExecuteAsync(null);

        Assert.Equal(1, _dialogs.PreviewCalls);
        var request = Assert.Single(_fake.Requests);
        Assert.Contains("Explain this response.", request.Messages[^1].Text, StringComparison.Ordinal);
        Assert.Contains("200", request.Messages[^1].Text, StringComparison.Ordinal);
        Assert.True(_panel.IsOpen);
    }

    [Fact]
    public async Task Explain_is_also_offered_for_a_failure()
    {
        await MakeReadyAsync();
        var tab = OpenTab();
        tab.Response.ShowReport(new SendReport(SendResult.Fail(SendFailureKind.Timeout, "boom-timeout"), []));
        Assert.True(tab.Response.IsExplainVisible);
        _fake.Enqueue(Answer());

        await tab.Response.ExplainCommand.ExecuteAsync(null);

        Assert.Contains("boom-timeout", _fake.Requests[0].Messages[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Generate_tests_sends_the_request_and_targets_the_post_response_script()
    {
        await MakeReadyAsync();
        var tab = OpenTab();
        tab.Url = "https://api.test/items";
        _fake.Enqueue(Answer());

        await tab.GenerateTestsCommand.ExecuteAsync(null);

        var text = Assert.Single(_fake.Requests).Messages[^1].Text;
        Assert.Contains("Write tests for this request.", text, StringComparison.Ordinal);
        Assert.Contains("https://api.test/items", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Write_description_documents_the_folder_and_makes_it_the_review_target()
    {
        await MakeReadyAsync();
        var folder = new FolderSettingsViewModel(FolderDefinition.Create("Billing"), false, new InMemoryCollectionStore(new InMemoryRequestStore()))
        {
            Children = [HttpRequestDefinition.Create("Pay") with { Url = "https://pay.test/charge" }],
            Assistant = _entry,
        };
        Assert.True(folder.IsWriteDescriptionVisible);
        _fake.Enqueue(Answer("Here:\n```markdown\n# Billing\n```"));

        await folder.WriteDescriptionCommand.ExecuteAsync(null);

        var text = Assert.Single(_fake.Requests).Messages[^1].Text;
        Assert.Contains("Billing", text, StringComparison.Ordinal);
        Assert.Contains("https://pay.test/charge", text, StringComparison.Ordinal);
        var review = new ProposalReviewViewModel(new DocumentationProposal("# Billing"), new ShellProposalTarget(_shell.Tabs) { Folder = folder });
        Assert.True(review.HasFolder);
    }

    [Fact]
    public void Write_description_is_hidden_without_a_ready_assistant()
    {
        var folder = new FolderSettingsViewModel(FolderDefinition.Create("F"), false, new InMemoryCollectionStore(new InMemoryRequestStore()))
        {
            Assistant = _entry,
        };
        Assert.False(folder.IsWriteDescriptionVisible);
        Assert.False(folder.WriteDescriptionCommand.CanExecute(null));
    }

    [Fact]
    public async Task Curl_text_opens_a_tab_without_any_provider_call()
    {
        await MakeReadyAsync();
        var vm = _shell.CreateNewRequestFromText();
        vm.Text = "curl -X POST https://api.test/things -H 'Content-Type: application/json' -d '{\"a\":1}'";

        await vm.GenerateCommand.ExecuteAsync(null);

        Assert.Equal(0, _fake.CallCount);
        Assert.Equal(0, _dialogs.PreviewCalls);
        Assert.Equal(Strings.AiGenerateConvertedLocally, vm.Message);
        var tab = _shell.Tabs.ActiveTab!;
        Assert.Equal("https://api.test/things", tab.Url);
        Assert.True(tab.IsNew);
    }

    [Fact]
    public async Task Other_text_goes_through_the_preview_and_the_provider()
    {
        await MakeReadyAsync();
        var vm = _shell.CreateNewRequestFromText();
        var closed = 0;
        vm.CloseRequested += (_, _) => closed++;
        Assert.False(vm.GenerateCommand.CanExecute(null));
        vm.Text = "a GET request listing the invoices of a customer";
        _fake.Enqueue(Answer());

        await vm.GenerateCommand.ExecuteAsync(null);

        Assert.Equal(1, closed);
        Assert.Equal(1, _dialogs.PreviewCalls);
        Assert.Equal(1, _fake.CallCount);
        Assert.Contains("listing the invoices", _fake.Requests[0].Messages[^1].Text, StringComparison.Ordinal);
        Assert.Empty(_shell.Tabs.Tabs);
    }

    [Fact]
    public async Task A_too_long_description_is_refused_without_a_call()
    {
        await MakeReadyAsync();
        var vm = _shell.CreateNewRequestFromText();
        vm.Text = new string('x', AiRequestGenerator.MaxTextLength + 1);

        await vm.GenerateCommand.ExecuteAsync(null);

        Assert.Equal(Strings.AiGenerateTextTooLong, vm.Message);
        Assert.Equal(0, _fake.CallCount);
    }

    [Fact]
    public async Task Palette_entries_follow_the_readiness()
    {
        Assert.Contains(Strings.PaletteToggleAssistant, Titles(_shell));
        Assert.Contains(Strings.PaletteAiSettings, Titles(_shell));
        Assert.DoesNotContain(Strings.PaletteNewRequestFromDescription, Titles(_shell));

        await MakeReadyAsync();

        Assert.Contains(Strings.PaletteNewRequestFromDescription, Titles(_shell));
    }

    [Fact]
    public async Task Palette_entries_raise_the_requests_of_the_views()
    {
        await MakeReadyAsync();
        var (settings, fromText) = (0, 0);
        _shell.AiSettingsRequested += (_, _) => settings++;
        _shell.NewRequestFromTextRequested += (_, _) => fromText++;
        var items = new CommandsPaletteSource(_shell).GetItems();

        await items.Single(i => i.Title == Strings.PaletteAiSettings).Execute();
        await items.Single(i => i.Title == Strings.PaletteNewRequestFromDescription).Execute();
        await items.Single(i => i.Title == Strings.PaletteToggleAssistant).Execute();

        Assert.Equal((1, 1), (settings, fromText));
        Assert.True(_panel.IsOpen);
    }

    [Fact]
    public void A_panel_set_up_request_raises_the_settings_request()
    {
        var raised = 0;
        _shell.AiSettingsRequested += (_, _) => raised++;
        _panel.SetUpCommand.Execute(null);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void The_proposal_target_edits_drafts_of_the_active_tab_only()
    {
        var tab = OpenTab();
        var target = new ShellProposalTarget(_shell.Tabs);
        tab.MarkSaved();
        Assert.False(tab.IsDirty);

        target.SetScript(Yaapic.Domain.Scripting.ScriptPhase.PostResponse, "yaapic.test('x', () => {});");
        Assert.True(tab.IsDirty);
        Assert.Equal("yaapic.test('x', () => {});", target.CurrentScript(Yaapic.Domain.Scripting.ScriptPhase.PostResponse));

        target.ReplaceActiveDraft(target.ActiveRequest! with { Url = "https://new.test" });
        Assert.Equal("https://new.test", tab.Url);
        Assert.Equal(tab.Id, target.ActiveRequest!.Id);

        target.OpenAsNew(HttpRequestDefinition.Create("Other"));
        Assert.Equal(2, _shell.Tabs.Tabs.Count);
    }

    [Fact]
    public async Task Document_this_request_is_a_panel_button_needing_a_ready_assistant_and_a_request()
    {
        OpenTab();
        Assert.False(_panel.DocumentRequestCommand.CanExecute(null));

        await MakeReadyAsync();
        _panel.Refresh();
        Assert.True(_panel.DocumentRequestCommand.CanExecute(null));
        _fake.Enqueue(Answer());
        await _panel.DocumentRequestCommand.ExecuteAsync(null);

        Assert.Contains("Write documentation for this.", Assert.Single(_fake.Requests).Messages[^1].Text, StringComparison.Ordinal);
    }

    private sealed class NoSecrets : ISecretRedactor
    {
        public string Redact(string text) => text;
    }

    private sealed class Dialogs : IAssistantDialogs
    {
        public int PreviewCalls { get; private set; }

        public Task<AiOutboundPreview?> ShowPreviewAsync(AiOutboundPreviewViewModel preview)
        {
            PreviewCalls++;
            return Task.FromResult<AiOutboundPreview?>(preview.Preview);
        }

        public Task ShowReviewAsync(ProposalReviewViewModel review) => Task.CompletedTask;

        public Task SetClipboardTextAsync(string text) => Task.CompletedTask;
    }
}
