using System.Net;
using System.Text;
using Yaapic.Composition;
using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Infrastructure.Secrets;
using Yaapic.Infrastructure.Storage;
using Yaapic.Infrastructure.Tests.EndToEnd;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Ai;
using Yaapic.ViewModels.Shell;

namespace Yaapic.Infrastructure.Tests.Composition;

public sealed class M9AssistantCompositionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-" + Guid.NewGuid().ToString("N"));
    private readonly string _data = Path.Combine(Path.GetTempPath(), "yaapic-data-" + Guid.NewGuid().ToString("N"));
    private readonly CountingHandler _handler = new();
    private readonly FakeDialogService _dialogs = new();

    public void Dispose()
    {
        TempWorkspace.Delete(_root);
        TempWorkspace.Delete(_data);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<ShellViewModel> CreateAsync()
    {
        var shell = AppComposition.CreateShell(
            _root, _dialogs, new FakeKeyProtectorFactory(new FakeKeyProtector("fake")), new DefaultVaultLocation(_data), [],
            userDataDirectory: _data, aiHandler: _handler);
        await shell.InitializeAsync();
        await shell.Vault.InitializeAsync();
        return shell;
    }

    [Fact]
    public async Task EverythingTheUserCanDoWhileTheAssistantIsOffStaysOffTheNetwork()
    {
        var shell = await CreateAsync();
        var panel = shell.Assistant!;
        var tab = shell.Tabs.ActiveTab!;

        shell.ToggleAssistantCommand.Execute(null);
        panel.InputText = "hello";
        await panel.SendCommand.ExecuteAsync(null);
        await tab.Assistant!.ExplainAsync(tab);
        await tab.Assistant.GenerateTestsAsync(tab);
        await panel.DocumentRequestCommand.ExecuteAsync(null);
        var fromText = shell.CreateNewRequestFromText();
        fromText.Text = "a request that lists the pets";
        await fromText.GenerateCommand.ExecuteAsync(null);
        shell.RequestAiSettings();
        var settings = shell.CreateAiSettings();
        await settings.LoadAsync(Ct);
        var setupRequested = false;
        shell.Vault.SetupRequested += (_, _) => setupRequested = true;
        settings.OpenVaultCommand.Execute(null);

        Assert.True(setupRequested);
        Assert.Equal(0, _handler.Count);
        Assert.False(File.Exists(Path.Combine(_root, ".yaapic", "ai.json")));
    }

    [Fact]
    public async Task OnceEnabledAndConsentedOneSendIsOneRequestToTheConfiguredHost()
    {
        var shell = await CreateAsync();
        await shell.Vault.SetupCommand.ExecuteAsync(null);
        Assert.Equal(VaultState.Unlocked, shell.Vault.State);
        var settings = shell.CreateAiSettings();
        await settings.LoadAsync(Ct);
        settings.Model = "test-model";
        settings.KeyText = "fake-key";
        await settings.SaveKeyCommand.ExecuteAsync(null);
        await settings.TurnOnCommand.ExecuteAsync(null);
        Assert.True(settings.IsEnabled, settings.ErrorMessage);
        Assert.True(shell.IsAiReady);

        shell.AssistantDialogs!.Target = new AcceptingDialogs();
        shell.Assistant!.InputText = "hello";
        await shell.Assistant.SendCommand.ExecuteAsync(null);

        Assert.Equal(1, _handler.Count);
        Assert.Equal("api.anthropic.com", _handler.Hosts.Single());
    }

    private sealed class AcceptingDialogs : IAssistantDialogs
    {
        public Task<AiOutboundPreview?> ShowPreviewAsync(AiOutboundPreviewViewModel preview) => Task.FromResult<AiOutboundPreview?>(preview.Result);

        public Task ShowReviewAsync(ProposalReviewViewModel review) => Task.CompletedTask;

        public Task SetClipboardTextAsync(string text) => Task.CompletedTask;
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Count => Hosts.Count;

        public List<string> Hosts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Hosts.Add(request.RequestUri!.Host);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("event: message_stop\ndata: {\"type\":\"message_stop\"}\n\n", Encoding.UTF8, "text/event-stream"),
            });
        }
    }
}
